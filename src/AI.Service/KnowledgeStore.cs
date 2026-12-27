using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace AI.Service;

public record Passage(Guid DocumentId, string Title, int Chunk, string Text, double Similarity);
public record IngestResult(Guid Id, string Title, int Chunks);

public sealed partial class KnowledgeStore(IConfiguration config, ModelClient model, ILogger<KnowledgeStore> logger)
{
    private string ConnectionString => config.GetConnectionString("Knowledge")
        ?? @"Server=(localdb)\MSSQLLocalDB;Database=SupportPilotKnowledge;Integrated Security=true";

    private async Task<SqlConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqlConnection(ConnectionString);
        try
        {
            await connection.OpenAsync(ct);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task InitializeAsync(CancellationToken ct)
    {
        var settings = new SqlConnectionStringBuilder(ConnectionString);
        var database = settings.InitialCatalog;
        if (string.IsNullOrWhiteSpace(database))
            throw new InvalidOperationException("The Knowledge connection must specify a database.");
        settings.InitialCatalog = "master";
        settings.ConnectTimeout = 5;
        await using (var master = new SqlConnection(settings.ConnectionString))
        {
            for (var attempt = 1; ; attempt++)
            {
                try { await master.OpenAsync(ct); break; }
                catch (SqlException ex) when (attempt < 10)
                {
                    logger.LogWarning("SQL Server connection attempt {Attempt} failed (SQL error {Number}): {Message}. Retrying.",
                        attempt, ex.Number, ex.Message);
                    await Task.Delay(TimeSpan.FromSeconds(3), ct);
                }
            }
            await using var exists = new SqlCommand("SELECT DB_ID(@name)", master);
            exists.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = database;
            if (await exists.ExecuteScalarAsync(ct) is null or DBNull)
            {
                using var quote = new SqlCommandBuilder();
                await using var create = new SqlCommand("CREATE DATABASE " + quote.QuoteIdentifier(database), master);
                await create.ExecuteNonQueryAsync(ct);
            }
        }

        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand($"""
            IF OBJECT_ID(N'dbo.KnowledgeChunks', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.KnowledgeChunks (
                    DocumentId uniqueidentifier NOT NULL,
                    Title nvarchar(200) NOT NULL,
                    ChunkIndex int NOT NULL,
                    Content nvarchar(max) NOT NULL,
                    Embedding vector({model.EmbeddingDimensions}) NOT NULL,
                    CONSTRAINT PK_KnowledgeChunks PRIMARY KEY (DocumentId, ChunkIndex)
                );
            END;
            IF OBJECT_ID(N'dbo.TicketSummaries', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.TicketSummaries (
                    TicketId int NOT NULL PRIMARY KEY,
                    Summary nvarchar(max) NOT NULL,
                    UpdatedAt datetimeoffset NOT NULL DEFAULT SYSDATETIMEOFFSET()
                );
            END;
            """, connection);
        await command.ExecuteNonQueryAsync(ct);
        await InitializePoliciesAsync(connection, ct);
    }

    private static string Vector(float[] values) =>
        "[" + string.Join(",", values.Select(x => x.ToString("R", CultureInfo.InvariantCulture))) + "]";

    public static IEnumerable<string> Chunk(string text, int size = 1000)
    {
        if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
        for (var start = 0; start < text.Length; start += size)
        {
            var chunk = text.Substring(start, Math.Min(size, text.Length - start)).Trim();
            if (chunk.Length > 0) yield return chunk;
        }
    }

    public async Task<IngestResult> IngestAsync(string title, string text, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var chunks = Chunk(text).ToArray();
        var vectors = new List<float[]>();
        foreach (var chunk in chunks) vectors.Add(await model.EmbedAsync(chunk, ct));
        await using var connection = await OpenAsync(ct);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(ct);
        for (var i = 0; i < chunks.Length; i++)
        {
            await using var command = new SqlCommand($"""
                INSERT INTO dbo.KnowledgeChunks(DocumentId,Title,ChunkIndex,Content,Embedding)
                VALUES (@id,@title,@chunk,@content,CAST(@embedding AS vector({model.EmbeddingDimensions})))
                """, connection, transaction);
            command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            command.Parameters.Add("@title", SqlDbType.NVarChar, 200).Value = title;
            command.Parameters.Add("@chunk", SqlDbType.Int).Value = i;
            command.Parameters.Add("@content", SqlDbType.NVarChar, -1).Value = chunks[i];
            command.Parameters.Add("@embedding", SqlDbType.NVarChar, -1).Value = Vector(vectors[i]);
            await command.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return new(id, title, chunks.Length);
    }

    public async Task<List<Passage>> SearchAsync(string question, CancellationToken ct)
    {
        var vector = Vector(await model.EmbedAsync(question, ct));
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand($"""
            SELECT TOP (4) DocumentId,Title,ChunkIndex,Content,
                VECTOR_DISTANCE('cosine', Embedding, CAST(@vector AS vector({model.EmbeddingDimensions}))) AS Distance
            FROM dbo.KnowledgeChunks
            ORDER BY Distance
            """, connection);
        command.Parameters.Add("@vector", SqlDbType.NVarChar, -1).Value = vector;
        var result = new List<Passage>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var similarity = 1 - reader.GetDouble(4);
            if (similarity >= 0.2) result.Add(new(reader.GetGuid(0), reader.GetString(1),
                reader.GetInt32(2), reader.GetString(3), similarity));
        }
        return result;
    }

    public async Task SaveSummaryAsync(int id, string summary, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand("""
            UPDATE dbo.TicketSummaries SET Summary=@summary, UpdatedAt=SYSDATETIMEOFFSET()
            WHERE TicketId=@id;
            IF @@ROWCOUNT = 0
                INSERT INTO dbo.TicketSummaries(TicketId,Summary) VALUES (@id,@summary);
            """, connection);
        command.Parameters.Add("@id", SqlDbType.Int).Value = id;
        command.Parameters.Add("@summary", SqlDbType.NVarChar, -1).Value = summary;
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<string?> GetSummaryAsync(int id, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqlCommand("SELECT Summary FROM dbo.TicketSummaries WHERE TicketId=@id", connection);
        command.Parameters.Add("@id", SqlDbType.Int).Value = id;
        return (string?)await command.ExecuteScalarAsync(ct);
    }
}
