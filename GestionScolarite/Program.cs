using GestionScolarite;
using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

// AJOUTÉ : gestion de l'authentification.
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

// Configuration du dossier des traductions.
builder.Services.AddLocalization(options =>
{
    options.ResourcesPath = "Resources";
});

// Traduction des vues et des validations.
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
    {
        options.DataAnnotationLocalizerProvider =
            (type, factory) =>
                factory.Create(typeof(SharedResource));
    });

// Configuration des langues disponibles.
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var cultures = new[]
    {
        new CultureInfo("fr-FR"),
        new CultureInfo("en-US"),
        new CultureInfo("ar-MA")
    };

    // Français par défaut.
    options.DefaultRequestCulture =
        new RequestCulture("fr-FR");

    options.SupportedCultures = cultures;
    options.SupportedUICultures = cultures;

    // Mémoriser la langue dans un cookie.
    options.RequestCultureProviders =
        new List<IRequestCultureProvider>
        {
            new CookieRequestCultureProvider()
        };
});

// MODIFIÉ : récupérer la connexion une seule fois.
var connectionString =
    builder.Configuration.GetConnectionString("ScolariteDb")
    ?? throw new InvalidOperationException(
        "Connexion ScolariteDb introuvable.");

// Contexte existant de gestion scolaire.
builder.Services.AddDbContext<ScolariteContext>(options =>
    options.UseSqlServer(connectionString));

// AJOUTÉ : contexte réservé à Identity.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// AJOUTÉ : configuration des utilisateurs et des rôles.
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Règles des mots de passe.
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;

    // Chaque utilisateur possède une adresse email unique.
    options.User.RequireUniqueEmail = true;

    // Configuration du verrouillage du compte.
    options.Lockout.MaxFailedAccessAttempts = 5;

    options.Lockout.DefaultLockoutTimeSpan =
        TimeSpan.FromMinutes(15);

    options.Lockout.AllowedForNewUsers = true;

    // Pour le développement local.
    options.SignIn.RequireConfirmedEmail = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// AJOUTÉ : configuration du cookie d'authentification.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";

    options.LogoutPath = "/Account/Logout";

    options.AccessDeniedPath = "/Account/AccessDenied";

    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);

    options.SlidingExpiration = true;

    options.Cookie.HttpOnly = true;

    options.Cookie.SecurePolicy =
        CookieSecurePolicy.Always;
});

// Service existant de traduction SQL.
builder.Services.AddScoped<TranslationService>();

// AJOUTÉ : vérifier la validité des sessions
// après la désactivation d'un compte.
builder.Services.Configure<SecurityStampValidatorOptions>(
    options =>
    {
        options.ValidationInterval = TimeSpan.Zero;
    });

var app = builder.Build();

// AJOUTÉ : création automatique des rôles Identity.
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    await IdentitySeeder.InitializeAsync(services);
}

// Appliquer la langue sélectionnée.
app.UseRequestLocalization();

// Gestion des erreurs.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

// AJOUTÉ : identifier l'utilisateur connecté.
app.UseAuthentication();

// Vérifier les autorisations de l'utilisateur.
app.UseAuthorization();

app.MapStaticAssets();

// Configuration des routes MVC.
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();