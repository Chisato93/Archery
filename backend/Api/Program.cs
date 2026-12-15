var builder = WebApplication.CreateBuilder(args);

var allowedOrigins = (builder.Configuration["CORS_ALLOWED_ORIGINS"]
    ?? "http://localhost:5173,http://127.0.0.1:5173")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddControllers();
builder.Services.AddScoped<IScanService, ScanService>();
builder.Services.AddHttpClient<ImageAnalysisClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Analysis:BaseUrl"] ?? "http://127.0.0.1:8001/");
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("Analysis:TimeoutSeconds", 30));
    client.MaxResponseContentBufferSize = 65536;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });

var app = builder.Build();
app.UseCors();
app.MapControllers();

app.MapGet("/api/health/", () => Results.Ok(new { status = "ok" }));

app.Run();
