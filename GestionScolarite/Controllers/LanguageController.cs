using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Localization;

namespace GestionScolarite.Controllers
{
    public class LanguageController : Controller
    {
        // Modifier la langue de l'application.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SetLanguage(
            string culture,
            string? returnUrl)
        {
            // Définir les langues autorisées.
            string[] supportedCultures =
            {
                "fr-FR",
                "en-US",
                "ar-MA"
            };

            // Vérifier la langue sélectionnée.
            if (!supportedCultures.Contains(culture))
            {
                culture = "fr-FR";
            }

            // Enregistrer la langue dans un cookie.
            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(
                    new RequestCulture(culture)),
                new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    IsEssential = true,
                    HttpOnly = true,
                    Secure = Request.IsHttps,
                    SameSite = SameSiteMode.Lax,
                    Path = "/"
                }
            );

            // Retourner vers la page actuelle.
            if (Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl!);
            }

            // Sinon, retourner à la page d'accueil.
            return RedirectToAction("Index", "Home");
        }
    }
}