using System.Text;
using CrmApi.Auth;
using CrmApi.Data;
using CrmApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// --- Database (SQL Server / LocalDB) ---
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// --- JWT authentication + role-based authorization (US-01) ---
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditService>();   // SEC-10: was never registered

// --- Phase 2 reminders (US-2.3, US-2.4): dry-run unless ENABLE_LIVE_NOTIFICATIONS=true ---
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<ReminderJobs>();
builder.Services.AddHostedService<ReminderWorker>();

var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
          ?? throw new InvalidOperationException("Missing 'Jwt' configuration section.");
if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32
    || jwt.Key.StartsWith("CHANGE_ME", StringComparison.OrdinalIgnoreCase))   // SEC-02
    throw new InvalidOperationException("Set a unique Jwt:Key of 32+ characters (env var Jwt__Key).");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                if (ctx.Request.Cookies.TryGetValue(AuthCookie.Name, out var t)) ctx.Token = t;
                return Task.CompletedTask;
            },
            // SEC-06: reject tokens whose user was deactivated or deleted
            OnTokenValidated = async ctx =>
            {
                var idClaim = ctx.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var active = int.TryParse(idClaim, out var id)
                             && await db.Users.AsNoTracking().AnyAsync(u => u.Id == id && u.IsActive);
                if (!active) ctx.Fail("User is inactive or no longer exists.");
            }
        };
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ClockSkew = TimeSpan.FromMinutes(1),
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
            NameClaimType = System.Security.Claims.ClaimTypes.Name
        };
    });
builder.Services.AddAuthorization();

// --- CORS (origins from config; default = Angular dev server) --- SEC-13
const string CorsPolicy = "Frontend";
var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
              ?? new[] { "http://localhost:4200" };
builder.Services.AddCors(o => o.AddPolicy(CorsPolicy, p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

// --- Rate limiting for login (SEC-03) ---
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Trial hosting without a certificate (Security__AllowInsecureHttp=true): no HTTPS redirect/HSTS, non-Secure login cookie. Never for real use.
var allowInsecureHttp = builder.Configuration.GetValue<bool>("Security:AllowInsecureHttp");
if (allowInsecureHttp)
    app.Logger.LogWarning("Insecure HTTP mode is ON (Security:AllowInsecureHttp). Passwords and the login cookie are not protected. For trial use only.");

// --- Create schema on startup; demo data only in Development (SEC-01) ---
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (app.Environment.IsDevelopment()) await DbSeeder.SeedAsync(db);
    else await db.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment()) app.MapOpenApi();
else
{
    // SEC-12, SEC-16: generic error body, no stack traces; HSTS
    app.UseExceptionHandler(a => a.Run(async ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await ctx.Response.WriteAsJsonAsync(new { message = "An unexpected error occurred." });
    }));
    if (!allowInsecureHttp) app.UseHsts();
}

app.Use(async (ctx, next) =>   // SEC-12 security headers
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    ctx.Response.Headers["Cache-Control"] = "no-store";
    await next();
});

if (!allowInsecureHttp) app.UseHttpsRedirection();
app.UseDefaultFiles();   // IIS hosting: the API also serves the built Angular app from wwwroot
app.UseStaticFiles();
app.UseRouting();   // after static files, so real files win over the index.html fallback
app.UseCors(CorsPolicy);
app.Use(async (ctx, next) =>   // CSRF: writes must carry the custom header
{
    var m = ctx.Request.Method;
    if (!HttpMethods.IsGet(m) && !HttpMethods.IsHead(m) && !HttpMethods.IsOptions(m)
        && ctx.Request.Headers[AuthCookie.CsrfHeader] != AuthCookie.CsrfValue)
    { ctx.Response.StatusCode = StatusCodes.Status400BadRequest; return; }
    await next();
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapFallbackToFile("{*path:regex(^(?!api/).*$)}", "index.html");   // deep links such as /leads; /api/* misses stay JSON 404s

app.Run();

// Lets CrmApi.Tests start the API in memory (WebApplicationFactory).
public partial class Program;
