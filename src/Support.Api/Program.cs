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
