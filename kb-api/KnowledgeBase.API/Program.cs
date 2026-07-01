using KnowledgeBase.API.Auth;
using KnowledgeBase.API.Services;
using KnowledgeBase.API.Data;
using Microsoft.AspNetCore.Authentication.Negotiate;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// -------------------------------------------------------------------------
// Windows Authentication via Negotiate (Kerberos / NTLM)
// IIS must have Windows Auth enabled and Anonymous Auth disabled
// -------------------------------------------------------------------------
builder.Services.AddAuthentication(NegotiateDefaults.AuthenticationScheme)
    .AddNegotiate();

// -------------------------------------------------------------------------
// AD group policy — swap "DOMAIN\KnowledgeBase-Users" with your real group
// -------------------------------------------------------------------------
var adGroup = builder.Configuration["Auth:AdGroup"] ?? "DOMAIN\\KnowledgeBase-Users";

builder.Services.AddAuthorization(options =>
{
    // Make this the default policy so every endpoint requires it
    var policy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .AddRequirements(new AdGroupRequirement(adGroup))
        .Build();

    options.DefaultPolicy = policy;
    options.FallbackPolicy = policy;
    options.AddPolicy(AuthPolicy.KnowledgeBaseUser, policy);
});

builder.Services.AddSingleton<IAuthorizationHandler, AdGroupAuthorizationHandler>();

// -------------------------------------------------------------------------
// CORS — allow React dev server (credentials: true required for Windows Auth)
// -------------------------------------------------------------------------
builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactApp", policy =>
        policy.WithOrigins(
                builder.Configuration["Cors:AllowedOrigins"]
                    ?? "http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials());   // <-- required for Windows Auth passthrough
});

// Database
builder.Services.AddDbContext<KnowledgeDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// App options
builder.Services.Configure<KnowledgeBaseOptions>(
    builder.Configuration.GetSection("KnowledgeBase"));

// Core services
builder.Services.AddSingleton<FileWatcherService>();
builder.Services.AddScoped<DocumentIndexService>();
builder.Services.AddScoped<EmbeddingService>();
builder.Services.AddScoped<VectorStoreService>();
builder.Services.AddScoped<QueryService>();
builder.Services.AddScoped<TextExtractorService>();

// Ollama (local embeddings)
builder.Services.AddHttpClient("Ollama", client =>
{
    client.BaseAddress = new Uri(
        builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434/");
    client.Timeout = TimeSpan.FromSeconds(120);
});

// Anthropic (answer generation)
builder.Services.AddHttpClient("Anthropic", client =>
{
    client.BaseAddress = new Uri("https://api.anthropic.com/v1/");
    client.DefaultRequestHeaders.Add("x-api-key",
        builder.Configuration["Anthropic:ApiKey"]);
    client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
});

builder.Services.AddHostedService<FileWatcherHostedService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("ReactApp");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Auto-migrate on startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<KnowledgeDbContext>();
    db.Database.Migrate();
}

app.Run();
