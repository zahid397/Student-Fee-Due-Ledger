using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using StudentFeeLedger.Api.Data;
using StudentFeeLedger.Api.Infrastructure;
using StudentFeeLedger.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var pgConn = builder.Configuration.GetConnectionString("PostgreSql")
    ?? Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? throw new InvalidOperationException("PostgreSQL connection string (ConnectionStrings__PostgreSql) is not configured.");

var redisConn = builder.Configuration.GetConnectionString("Redis")
    ?? Environment.GetEnvironmentVariable("REDIS_URL");

builder.Services.AddDbContext<LedgerDbContext>(options =>
    options.UseNpgsql(pgConn));

// Redis is optional/fail-open: if unreachable at startup, backend still serves financial transactions safely.
builder.Services.AddSingleton<IConnectionMultiplexer?>(sp =>
{
    if (string.IsNullOrWhiteSpace(redisConn)) return null;
    try
    {
        var options = ConfigurationOptions.Parse(redisConn);
        options.AbortOnConnectFail = false;
        options.ConnectTimeout = 2000;
        return ConnectionMultiplexer.Connect(options);
    }
    catch (Exception ex)
    {
        var logger = sp.GetRequiredService<ILogger<Program>>();
        logger.LogWarning(ex, "Could not connect to Redis at {RedisConn}; continuing with cache disabled.", redisConn);
        return null;
    }
});

builder.Services.AddSingleton<IReferenceCache, RedisCacheService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<StudentEnrollmentService>();
builder.Services.AddScoped<PaymentLedgerService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Student Fee & Due Ledger API", Version = "v1" });
});

var allowedOrigins = (builder.Configuration["CORS_ALLOWED_ORIGINS"] ?? "http://localhost:5173,http://localhost:3000")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    await DatabaseInitializer.EnsureSchemaAsync(db, logger);
}

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.Run();

public partial class Program { }
