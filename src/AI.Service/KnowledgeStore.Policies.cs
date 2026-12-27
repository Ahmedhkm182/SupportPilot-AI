using System.Data;
using Microsoft.Data.SqlClient;

namespace AI.Service;

public record PolicyVersion(Guid Id, Guid DocumentId, int Version, string Title, string Text,
    string State, DateTimeOffset UpdatedAt);

public static class PolicyWorkflow
{
    public const string Draft = "Draft", InReview = "InReview", Published = "Published", Superseded = "Superseded";
    public static bool CanTransition(string from, string to) => (from, to) is
        (Draft, InReview) or (InReview, Draft) or (InReview, Published);
}

public sealed partial class KnowledgeStore
{
    private static async Task InitializePoliciesAsync(SqlConnection connection, CancellationToken ct)
    {
        await using var cmd = new SqlCommand("""
            IF OBJECT_ID(N'dbo.PolicyVersions', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.PolicyVersions (
                    Id uniqueidentifier NOT NULL PRIMARY KEY,
                    DocumentId uniqueidentifier NOT NULL,
                    Version int NOT NULL,
                    Title nvarchar(200) NOT NULL,
                    Content nvarchar(max) NOT NULL,
                    State nvarchar(20) NOT NULL,
                    UpdatedAt datetimeoffset NOT NULL DEFAULT SYSDATETIMEOFFSET(),
                    CONSTRAINT UQ_PolicyVersions_DocumentVersion UNIQUE (DocumentId, Version)
                );
            END;
            INSERT INTO dbo.PolicyVersions (Id,DocumentId,Version,Title,Content,State)
            SELECT c.DocumentId,c.DocumentId,1,MAX(c.Title),
                STRING_AGG(CONVERT(nvarchar(max),c.Content), N' ') WITHIN GROUP (ORDER BY c.ChunkIndex), N'Published'
            FROM dbo.KnowledgeChunks c
            WHERE NOT EXISTS (SELECT 1 FROM dbo.PolicyVersions p WHERE p.Id=c.DocumentId)
            GROUP BY c.DocumentId;
            """, connection);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static PolicyVersion ReadPolicy(SqlDataReader r) =>
        new(r.GetGuid(0), r.GetGuid(1), r.GetInt32(2), r.GetString(3), r.GetString(4),
            r.GetString(5), r.GetDateTimeOffset(6));

    private const string PolicyColumns = "Id,DocumentId,Version,Title,Content,State,UpdatedAt";

    public async Task<List<PolicyVersion>> ListPoliciesAsync(CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = new SqlCommand("SELECT " + PolicyColumns +
            " FROM dbo.PolicyVersions ORDER BY DocumentId, Version DESC", connection);
        var result = new List<PolicyVersion>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) result.Add(ReadPolicy(reader));
        return result;
    }

    public async Task<PolicyVersion?> GetPolicyAsync(Guid id, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = new SqlCommand("SELECT " + PolicyColumns + " FROM dbo.PolicyVersions WHERE Id=@id", connection);
        cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadPolicy(reader) : null;
    }

    public async Task<PolicyVersion> CreateDraftAsync(string title, string text, Guid? documentId, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var doc = documentId ?? Guid.NewGuid();
        var version = 1;
        if (documentId.HasValue)
        {
            await using var check = new SqlCommand("""
                SELECT Version,State FROM dbo.PolicyVersions WITH (UPDLOCK,HOLDLOCK)
                WHERE DocumentId=@doc ORDER BY Version DESC
                """, connection, tx);
            check.Parameters.Add("@doc", SqlDbType.UniqueIdentifier).Value = doc;
            await using var reader = await check.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) throw new KeyNotFoundException("Policy not found.");
            if (reader.GetString(1) != PolicyWorkflow.Published)
                throw new InvalidOperationException("Finish the current version before creating another.");
            version = reader.GetInt32(0) + 1;
        }
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var insert = new SqlCommand("""
            INSERT INTO dbo.PolicyVersions (Id,DocumentId,Version,Title,Content,State,UpdatedAt)
            VALUES (@id,@doc,@version,@title,@content,N'Draft',@now)
            """, connection, tx);
        insert.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        insert.Parameters.Add("@doc", SqlDbType.UniqueIdentifier).Value = doc;
        insert.Parameters.Add("@version", SqlDbType.Int).Value = version;
        insert.Parameters.Add("@title", SqlDbType.NVarChar, 200).Value = title;
        insert.Parameters.Add("@content", SqlDbType.NVarChar, -1).Value = text;
        insert.Parameters.Add("@now", SqlDbType.DateTimeOffset).Value = now;
        await insert.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
        return new(id, doc, version, title, text, PolicyWorkflow.Draft, now);
    }

    public async Task<bool> EditDraftAsync(Guid id, string title, string text, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var cmd = new SqlCommand("""
            UPDATE dbo.PolicyVersions SET Title=@title, Content=@content, UpdatedAt=SYSDATETIMEOFFSET()
            WHERE Id=@id AND State=N'Draft'
            """, connection);
        cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        cmd.Parameters.Add("@title", SqlDbType.NVarChar, 200).Value = title;
        cmd.Parameters.Add("@content", SqlDbType.NVarChar, -1).Value = text;
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }

    public async Task<bool> MovePolicyAsync(Guid id, string target, CancellationToken ct)
    {
        var policy = await GetPolicyAsync(id, ct) ?? throw new KeyNotFoundException("Policy not found.");
        if (!PolicyWorkflow.CanTransition(policy.State, target)) return false;
        var chunks = target == PolicyWorkflow.Published ? Chunk(policy.Text).ToArray() : [];
        var vectors = new List<float[]>();
        foreach (var chunk in chunks) vectors.Add(await model.EmbedAsync(chunk, ct));

        await using var connection = await OpenAsync(ct);
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        // The revision timestamp also detects edits and review cycles during embedding.
        await using var move = new SqlCommand("""
            UPDATE dbo.PolicyVersions SET State=@target, UpdatedAt=SYSDATETIMEOFFSET()
            WHERE Id=@id AND State=@state AND UpdatedAt=@updated
            """, connection, tx);
        move.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
        move.Parameters.Add("@target", SqlDbType.NVarChar, 20).Value = target;
        move.Parameters.Add("@state", SqlDbType.NVarChar, 20).Value = policy.State;
        move.Parameters.Add("@updated", SqlDbType.DateTimeOffset).Value = policy.UpdatedAt;
        if (await move.ExecuteNonQueryAsync(ct) != 1) return false;
        if (target == PolicyWorkflow.Published)
        {
            await using var retire = new SqlCommand("""
                DELETE c FROM dbo.KnowledgeChunks c
                INNER JOIN dbo.PolicyVersions p ON p.Id=c.DocumentId
                WHERE p.DocumentId=@doc AND p.Id<>@id AND p.State=N'Published';
                UPDATE dbo.PolicyVersions SET State=N'Superseded',UpdatedAt=SYSDATETIMEOFFSET()
                WHERE DocumentId=@doc AND Id<>@id AND State=N'Published';
                """, connection, tx);
            retire.Parameters.Add("@doc", SqlDbType.UniqueIdentifier).Value = policy.DocumentId;
            retire.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            await retire.ExecuteNonQueryAsync(ct);
            for (var i = 0; i < chunks.Length; i++)
            {
                await using var insert = new SqlCommand($"""
                    INSERT INTO dbo.KnowledgeChunks(DocumentId,Title,ChunkIndex,Content,Embedding)
                    VALUES (@id,@title,@chunk,@content,CAST(@embedding AS vector({model.EmbeddingDimensions})))
                    """, connection, tx);
                insert.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
                insert.Parameters.Add("@title", SqlDbType.NVarChar, 200).Value = policy.Title;
                insert.Parameters.Add("@chunk", SqlDbType.Int).Value = i;
                insert.Parameters.Add("@content", SqlDbType.NVarChar, -1).Value = chunks[i];
                insert.Parameters.Add("@embedding", SqlDbType.NVarChar, -1).Value = Vector(vectors[i]);
                await insert.ExecuteNonQueryAsync(ct);
            }
        }
        await tx.CommitAsync(ct);
        return true;
    }
}
