using CMS.API.Infrastructure;
using CMS.API.Repositories;

var builder = WebApplication.CreateBuilder(args);

const string CorsPolicy = "LocalhostCors";

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "CMS API", Version = "v1" });
});

// CORS — allow any localhost origin (Angular dev server on :4200, etc.).
builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicy, policy =>
        policy.SetIsOriginAllowed(origin => new Uri(origin).Host == "localhost")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

// Data access.
builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
builder.Services.AddScoped<IAppRoleRepository, AppRoleRepository>();
builder.Services.AddScoped<ILookupRepository, LookupRepository>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "CMS API v1");
    c.RoutePrefix = "swagger";
});

app.UseCors(CorsPolicy);
app.MapControllers();

app.Run();

// Exposed so the xUnit test project (WebApplicationFactory) can reference the entry point.
public partial class Program { }
