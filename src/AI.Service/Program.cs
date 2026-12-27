using AI.Service;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddOpenApi();
var modelTimeout = builder.Configuration.GetValue<int?>("AI:TimeoutSeconds") ?? 90;
builder.Services.AddHttpClient("model", client => client.Timeout = TimeSpan.FromSeconds(modelTimeout));
builder.Services.AddHttpClient("support", client =>
    client.BaseAddress = new Uri(builder.Configuration["Support:BaseUrl"] ?? "http://localhost:5080/"));
builder.Services.AddSingleton<ModelClient>();
builder.Services.AddSingleton<KnowledgeStore>();
builder.Services.AddSingleton<KnowledgeReadiness>();
builder.Services.AddSingleton<Assistant>();
builder.Services.AddHostedService<KnowledgeInitializer>();
builder.Services.AddHostedService<TicketConsumer>();

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "AI Service v1"));
}
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api") &&
        !context.RequestServices.GetRequiredService<KnowledgeReadiness>().IsReady)
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsJsonAsync(new { error = "AI knowledge database is not ready." });
        return;
    }
    await next(context);
});
app.MapControllers();
app.Run();
