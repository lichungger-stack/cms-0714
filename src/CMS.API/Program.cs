using CMS.API.Infrastructure;
using CMS.API.Repositories;
using CMS.API.Services;
using Dapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

const string CorsPolicy = "LocalhostCors";

// Dapper type handlers — SQL Server `date` <-> DateOnly (Course.ScheduleOn/ScheduleOff).
// Dapper registers the DateOnly? variant alongside this one, which CourseQuery's range
// filters rely on. Add a TimeOnlyTypeHandler here if/when a `time` column first appears.
SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());

// QuestPDF Community license + embedded CJK font for the course "Save as PDF" export. Set once at
// startup: QuestPDF throws at first render without a license, and the font must be registered
// before any document composes. Fails fast if the embedded font is missing.
PdfSetup.ConfigureQuestPdf();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "CMS API", Version = "v1" });

    // Lets Swagger UI send "Authorization: Bearer <token>" — without this every endpoint but
    // /api/Auth/login answers 401 from the UI and looks broken.
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the accessToken from POST /api/Auth/login (no 'Bearer ' prefix).",
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
        }] = [],
    });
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
builder.Services.AddScoped<IAppUserRepository, AppUserRepository>();
builder.Services.AddScoped<IPublishStatusRepository, PublishStatusRepository>();
builder.Services.AddScoped<IPartnerRepository, PartnerRepository>();
builder.Services.AddScoped<ICourseGroupRepository, CourseGroupRepository>();
builder.Services.AddScoped<ICourseRepository, CourseRepository>();
builder.Services.AddScoped<IFeaturedPromoItemRepository, FeaturedPromoItemRepository>();
builder.Services.AddScoped<IAuthRepository, AuthRepository>();
builder.Services.AddScoped<ILookupRepository, LookupRepository>();

// Stateless QuestPDF one-pager composer for the course "Save as PDF" endpoint.
builder.Services.AddSingleton<ICoursePdfComposer, CoursePdfComposer>();

// Stateless token builder — the signing key is passed in per call, read from SysConfig at runtime.
builder.Services.AddSingleton<JwtTokenFactory>();

// ---- Authentication / authorization ----
//
// Tokens are validated against the same SysConfig 'symmetricSecurityKey' they are signed with
// (see SigningKeyProvider). The token has no issuer or audience — JwtTokenFactory writes neither —
// so both checks are off here; turning either on would reject every token the API itself issues.
builder.Services.AddSingleton<SigningKeyProvider>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<SigningKeyProvider>((options, keys) =>
    {
        // Claim types are written verbatim on the way out, so don't remap them on the way in:
        // the default inbound map would rewrite "role" to the ClaimTypes.Role URI and quietly
        // break RoleClaimType below.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new()
        {
            ValidateIssuerSigningKey = true,
            // Resolved per validation rather than assigned here, so a cold start never touches SQL.
            IssuerSigningKeyResolver = (_, _, _, _) => [keys.Key],
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtTokenFactory.UserIdClaimType,
            // "role" is not the .NET ClaimTypes.Role URI (docs/backend-conventions.md), so any
            // [Authorize(Roles = ...)] only works because of this line.
            RoleClaimType = JwtTokenFactory.RoleClaimType,
        };
    });

// Every endpoint requires an authenticated user unless it opts out with [AllowAnonymous] — which
// only AuthController does. A fallback policy (rather than a global AuthorizeFilter) is what makes
// [AllowAnonymous] win, since the fallback applies solely to endpoints with no authorization
// metadata of their own.
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "CMS API v1");
    c.RoutePrefix = "swagger";
});

app.UseCors(CorsPolicy);

// Order matters: CORS first, so a 401 still carries the CORS headers and the browser surfaces the
// status to Angular instead of an opaque cross-origin error.
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Exposed so the xUnit test project (WebApplicationFactory) can reference the entry point.
public partial class Program { }
