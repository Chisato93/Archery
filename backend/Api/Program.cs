var builder = WebApplication.CreateBuilder(args);

var allowedOrigins = (builder.Configuration["CORS_ALLOWED_ORIGINS"]
    ?? "http://localhost:5173,http://127.0.0.1:5173")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();

app.MapGet("/api/health/", () => Results.Ok(new { status = "ok" }));

app.Run();
