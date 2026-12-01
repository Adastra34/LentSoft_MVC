using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using LentSoft.Web.Data;
using LentSoft.Web.Services;
using LentSoft.Web.Services.FrameModels;
using LentSoft.Web.Services.Reviews;
using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.HttpOverrides;

// ── Culture Configuration (Pesos Colombianos - COP) ──
var cultureInfo = new System.Globalization.CultureInfo("es-CO");
cultureInfo.NumberFormat.CurrencySymbol = "COP $";
cultureInfo.NumberFormat.CurrencyDecimalDigits = 0;
cultureInfo.NumberFormat.CurrencyGroupSeparator = ".";
cultureInfo.NumberFormat.CurrencyDecimalSeparator = ",";
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = cultureInfo;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = cultureInfo;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWindowsService();

// ── JWT Secret Key Validations (Fail-Fast) ──
var jwtPasswordKey = builder.Configuration["PasswordResetJwt:SecretKey"];
if (string.IsNullOrEmpty(jwtPasswordKey) || 
    jwtPasswordKey == "CONFIGURAR_EN_USER_SECRETS_O_VARIABLE_DE_ENTORNO" || 
    jwtPasswordKey.Length < 16)
{
    throw new InvalidOperationException("La clave secreta para PasswordResetJwt no está configurada o es demasiado corta.");
}

var jwtSaleKey = builder.Configuration["SaleConfirmationJwt:SecretKey"];
if (string.IsNullOrEmpty(jwtSaleKey) || 
    jwtSaleKey == "CONFIGURAR_EN_USER_SECRETS_O_VARIABLE_DE_ENTORNO" || 
    jwtSaleKey.Length < 16)
{
    throw new InvalidOperationException("La clave secreta para SaleConfirmationJwt no está configurada o es demasiado corta.");
}

var mobileJwtValidationKey = builder.Configuration["MobileJwt:SecretKey"];
if (string.IsNullOrEmpty(mobileJwtValidationKey) || 
    mobileJwtValidationKey == "CONFIGURAR_EN_USER_SECRETS_O_VARIABLE_DE_ENTORNO" || 
    mobileJwtValidationKey.Length < 32)
{
    throw new InvalidOperationException("La clave secreta para MobileJwt no está configurada o tiene menos de 32 caracteres.");
}

var geminiApiKey = builder.Configuration["Gemini:ApiKey"];
if (string.IsNullOrEmpty(geminiApiKey) || geminiApiKey == "CONFIGURAR_TU_API_KEY_DE_GEMINI")
{
    throw new InvalidOperationException("La API key de Gemini no está configurada. Establece 'Gemini:ApiKey' en appsettings.Development.json o en variables de entorno.");
}

// ── Database ──
builder.Services.AddDbContext<LentSoftDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    var useSqlite = builder.Configuration.GetValue<bool>("UseSqlite", false) 
                    || string.IsNullOrEmpty(connectionString) 
                    || connectionString.Contains(".db", StringComparison.OrdinalIgnoreCase);

    if (useSqlite)
    {
        var dbPath = connectionString?.Contains(".db", StringComparison.OrdinalIgnoreCase) == true
            ? connectionString
            : "Data Source=LentSoft.db";
        options.UseSqlite(dbPath);
    }
    else
    {
        options.UseSqlServer(connectionString);
    }
    options.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
});

// ── Configuration Options ──
builder.Services.Configure<InventorySettings>(builder.Configuration.GetSection(InventorySettings.SectionName));
builder.Services.Configure<FileStorageSettings>(builder.Configuration.GetSection(FileStorageSettings.SectionName));
builder.Services.AddHttpContextAccessor();

// ── Services (DI) ──
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<ISupplierGateway, MockSupplierGateway>();
builder.Services.AddScoped<IFileStorage, LocalFileStorageService>();
builder.Services.AddScoped<IFileStorageService, LocalFileStorageService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IFavoriteService, FavoriteService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<IPdfInvoiceService, PdfInvoiceService>();
builder.Services.AddScoped<IPdfPurchaseOrderService, PdfPurchaseOrderService>();
builder.Services.AddScoped<IPagoVentaService, PagoVentaService>();
builder.Services.AddScoped<IPdfReciboService, PdfReciboService>();
builder.Services.AddScoped<IPasarelaPagoService, PasarelaPagoService>();
builder.Services.AddScoped<IVentasService, VentasService>();
builder.Services.AddScoped<IPqrsService, PqrsService>();
builder.Services.AddSingleton<IPasswordResetTokenService, PasswordResetTokenService>();
builder.Services.AddSingleton<ISaleConfirmationTokenService, SaleConfirmationTokenService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IChatAgentService, ChatAgentService>();
builder.Services.AddScoped<IMobileJwtService, MobileJwtService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ILoginAttemptService, LoginAttemptService>();
builder.Services.AddSingleton<IReviewStore, JsonReviewStore>();
builder.Services.AddSingleton<IFrameModelStore, JsonFrameModelStore>();

// ── Authentication (Cookie-based for Web, JWT Bearer for Mobile API) ──
var mobileJwtSettings = builder.Configuration.GetSection("MobileJwt");
var mobileJwtKey = mobileJwtSettings["SecretKey"] ?? throw new InvalidOperationException("La clave secreta para MobileJwt no está configurada.");
var mobileJwtIssuer = mobileJwtSettings["Issuer"] ?? throw new InvalidOperationException("El emisor (Issuer) para MobileJwt no está configurado.");
var mobileJwtAudience = mobileJwtSettings["Audience"] ?? throw new InvalidOperationException("La audiencia (Audience) para MobileJwt no está configurada.");

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.LoginPath = "/Auth/Login";
        options.LogoutPath = "/Auth/Logout";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.Cookie.Name = "LentSoft.Auth";
        options.Cookie.HttpOnly = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(24);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var userIdClaim = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(userIdClaim, out var userId))
                {
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<LentSoftDbContext>();
                var userState = await db.Users.AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => new { u.Activo, u.Role })
                    .FirstOrDefaultAsync();

                var currentRoleClaim = context.Principal?.FindFirst(ClaimTypes.Role)?.Value;

                if (userState == null || !userState.Activo || !string.Equals(userState.Role, currentRoleClaim, StringComparison.OrdinalIgnoreCase))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            }
        };
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.RequireHttpsMetadata = false;
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = mobileJwtIssuer,
            ValidateAudience = true,
            ValidAudience = mobileJwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(mobileJwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

// ── HTTP Clients ──
builder.Services.AddHttpClient("Gemini");

// ── Rate Limiting (protección del endpoint /Chat/Ask) ──
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("chat", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 2
            }));
});

// ── MVC ──
builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });

// â”€â”€ Response Compression â”€â”€
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = new[]
    {
        "text/css",
        "application/javascript",
        "text/javascript",
        "application/json",
        "image/svg+xml"
    };
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

var app = builder.Build();

// ── Middleware Pipeline ──
// 1. Forwarded Headers (Cloudflare Tunnel / Reverse Proxy) - PRIMER middleware
var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedHeadersOptions.KnownNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);

// 2. BaseUrl configuration (App:BaseUrl = https://lentsoft.dpdns.org en Production)
var configuredBaseUrl = app.Configuration["App:BaseUrl"];
if (!string.IsNullOrWhiteSpace(configuredBaseUrl) && Uri.TryCreate(configuredBaseUrl, UriKind.Absolute, out var baseUri))
{
    app.Use((context, next) =>
    {
        context.Request.Scheme = baseUri.Scheme;
        context.Request.Host = new HostString(baseUri.Authority);
        return next();
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (!app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}
app.UseResponseCompression();
var contentTypeProvider = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".wasm"] = "application/wasm";
contentTypeProvider.Mappings[".task"] = "application/octet-stream";
contentTypeProvider.Mappings[".apk"] = "application/vnd.android.package-archive";

app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = contentTypeProvider
});
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// ── Routes ──
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// ── Database migration + seed on startup ──
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("AutoMigrate", true))
{
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<LentSoftDbContext>();
        if (db.Database.IsSqlite())
        {
            db.Database.EnsureCreated();
            try { db.Database.ExecuteSqlRaw("ALTER TABLE Products ADD COLUMN Sku TEXT NULL;"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE Products ADD COLUMN CostoCompra TEXT NULL;"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE Products ADD COLUMN StockMinimo INTEGER NOT NULL DEFAULT 10;"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE Products ADD COLUMN Ubicacion TEXT NULL;"); } catch { }
            try { db.Database.ExecuteSqlRaw("CREATE UNIQUE INDEX IF NOT EXISTS IX_Products_Sku ON Products (Sku) WHERE Sku IS NOT NULL;"); } catch { }
            try { db.Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS IX_Products_SupplierId ON Products (SupplierId);"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE InventoryMovements ADD COLUMN Motivo TEXT NOT NULL DEFAULT 'Otro';"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE InventoryMovements ADD COLUMN Nota TEXT NULL;"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE InventoryMovements ADD COLUMN StockResultante INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE InventoryMovements ADD COLUMN Referencia TEXT NULL;"); } catch { }
            try { db.Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS IX_InventoryMovements_ProductId_Fecha ON InventoryMovements (ProductId, Fecha DESC);"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE Suppliers ADD COLUMN TiempoEntregaDias INTEGER NULL;"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE Suppliers ADD COLUMN Direccion TEXT NULL;"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE SupplierOrders ADD COLUMN CantidadRecibida INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { db.Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS IX_SupplierOrders_SupplierId_Estado ON SupplierOrders (SupplierId, Estado);"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE SalesOrders ADD COLUMN ProductId INTEGER NULL;"); } catch { }
            try { db.Database.ExecuteSqlRaw("ALTER TABLE SalesOrders ADD COLUMN FormulaOpticaId INTEGER NULL;"); } catch { }
            try { db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS Pqrs (Id INTEGER PRIMARY KEY AUTOINCREMENT, Tipo TEXT NOT NULL, Asunto TEXT NOT NULL, Mensaje TEXT NOT NULL, Estado TEXT NOT NULL, FechaCreacion TEXT NOT NULL, RespuestaAdmin TEXT NULL, FechaRespuesta TEXT NULL, UserId INTEGER NOT NULL, Radicado TEXT NULL);"); } catch { }
            try { db.Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS ProductImages (Id INTEGER PRIMARY KEY AUTOINCREMENT, ProductId INTEGER NOT NULL, ImagenUrl TEXT NOT NULL, Orden INTEGER NOT NULL DEFAULT 0, FechaCreacion TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, CONSTRAINT FK_ProductImages_Products_ProductId FOREIGN KEY (ProductId) REFERENCES Products (Id) ON DELETE CASCADE);"); } catch { }
            try { db.Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS IX_ProductImages_ProductId ON ProductImages (ProductId);"); } catch { }
        }
        else
        {
            db.Database.Migrate();
        }
        DbSeeder.Seed(db);
    }
}

app.Run();
