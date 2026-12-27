using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Support.Api.Data;
using Support.Api.Domain;
using Support.Api.Events;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<SupportDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Support")));
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.AddScoped<TicketChanges>();
builder.Services.AddHostedService<OutboxPublisher>();

var app = builder.Build();
app.Use(async (context, next) =>
{
    try { await next(context); }
    catch (ArgumentException exception) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error = exception.Message });
    }
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Support API v1"));
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
            await db.Database.EnsureCreatedAsync();
            // Existing development databases were created before the outbox was introduced.
            await db.Database.ExecuteSqlRawAsync("""
        IF COL_LENGTH('dbo.Tickets', 'CustomerReference') IS NULL
            ALTER TABLE dbo.Tickets ADD CustomerReference nvarchar(100) NULL;
        IF COL_LENGTH('dbo.Tickets', 'CustomerName') IS NULL
            ALTER TABLE dbo.Tickets ADD CustomerName nvarchar(100) NULL;
        IF COL_LENGTH('dbo.Tickets', 'AssignedTo') IS NULL
            ALTER TABLE dbo.Tickets ADD AssignedTo nvarchar(100) NULL;
        IF COL_LENGTH('dbo.Tickets', 'Priority') IS NULL
            ALTER TABLE dbo.Tickets ADD Priority nvarchar(16) NOT NULL CONSTRAINT DF_Tickets_Priority DEFAULT N'Normal';
        IF COL_LENGTH('dbo.Tickets', 'SlaTracked') IS NULL
            ALTER TABLE dbo.Tickets ADD SlaTracked bit NOT NULL CONSTRAINT DF_Tickets_SlaTracked DEFAULT 0;
        IF COL_LENGTH('dbo.Tickets', 'FirstResponseAt') IS NULL
            ALTER TABLE dbo.Tickets ADD FirstResponseAt datetimeoffset NULL;
        IF COL_LENGTH('dbo.Tickets', 'ResolvedAt') IS NULL
            ALTER TABLE dbo.Tickets ADD ResolvedAt datetimeoffset NULL;
        IF COL_LENGTH('dbo.TicketMessages', 'Sender') IS NULL
            ALTER TABLE dbo.TicketMessages ADD Sender nvarchar(16) NOT NULL CONSTRAINT DF_TicketMessages_Sender DEFAULT N'Unknown';
        IF OBJECT_ID(N'dbo.TicketHistory', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.TicketHistory (
                Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                TicketId int NOT NULL REFERENCES dbo.Tickets(Id) ON DELETE CASCADE,
                Type nvarchar(64) NOT NULL,
                Detail nvarchar(250) NOT NULL,
                CreatedAt datetimeoffset NOT NULL
            );
            CREATE INDEX IX_TicketHistory_TicketId ON dbo.TicketHistory(TicketId);
        END;
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Tickets_CustomerReference' AND object_id = OBJECT_ID('dbo.Tickets'))
            EXEC('CREATE INDEX IX_Tickets_CustomerReference ON dbo.Tickets(CustomerReference)');
        IF OBJECT_ID(N'dbo.OutboxMessages', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.OutboxMessages (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                EventType nvarchar(100) NOT NULL,
                Payload nvarchar(max) NOT NULL,
                CreatedAt datetimeoffset NOT NULL,
                PublishedAt datetimeoffset NULL
            );
            CREATE INDEX IX_OutboxMessages_PublishedAt ON dbo.OutboxMessages(PublishedAt);
        END
        """);
            break;
        }
        catch (Microsoft.Data.SqlClient.SqlException) when (attempt < 30)
        {
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}

app.MapHub<TicketHub>("/hubs/tickets");
app.MapControllers();
app.Run();
