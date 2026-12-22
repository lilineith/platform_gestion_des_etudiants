using GestionScolarite;
using GestionScolarite.Data;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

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

// Connexion à SQL Server.
builder.Services.AddDbContext<ScolariteContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("ScolariteDb")));

// AJOUTÉ : enregistrer le service de traduction SQL.
// Une instance est créée pour chaque requête HTTP.
builder.Services.AddScoped<TranslationService>();

var app = builder.Build();

// Appliquer la langue sélectionnée.
app.UseRequestLocalization();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();