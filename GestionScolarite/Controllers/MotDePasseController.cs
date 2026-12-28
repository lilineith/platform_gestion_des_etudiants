using GestionScolarite.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace GestionScolarite.Controllers;

[Authorize(Roles = "Admin,Enseignant,Etudiant")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MotDePasseController(UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> connexion,
    IStringLocalizer<MotDePasseController> textes) : Controller
{
    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index([FromForm] string? actuel,
        [FromForm] string? nouveau, [FromForm] string? confirmation)
    {
        var compte = await users.GetUserAsync(User);
        if (compte == null || !compte.EstActif)
        {
            await connexion.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }
        IActionResult Echec(string cle)
        {
            ModelState.Clear();
            ModelState.AddModelError("", textes[cle].Value);
            return View("Index");
        }
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(actuel) ||
            string.IsNullOrWhiteSpace(nouveau) || nouveau.Length > 128)
            return Echec("Rules");
        if (nouveau != confirmation) return Echec("Mismatch");
        if (nouveau == actuel) return Echec("Same");

        var resultat = await users.ChangePasswordAsync(compte, actuel, nouveau);
        if (!resultat.Succeeded)
        {
            var codes = resultat.Errors.Select(e => e.Code).ToList();
            if (codes.Contains("PasswordMismatch")) return Echec("Wrong");
            return Echec(codes.Any(c => c.StartsWith("Password")) ? "Rules" : "Error");
        }
        await connexion.RefreshSignInAsync(compte);
        TempData["PasswordOK"] = textes["Success"].Value;
        return RedirectToAction(nameof(Index));
    }

    // ÉTAPE 44 : génération du lien réservée à l'Admin
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GenererLien([FromForm] string? userId, [FromForm] string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return RedirectToLocal(returnUrl);

        var compte = await users.FindByIdAsync(userId);
        if (compte == null)
        {
            TempData["ResetErreur"] = textes["MissingUser"].Value;
            return RedirectToLocal(returnUrl);
        }

        var token = await users.GeneratePasswordResetTokenAsync(compte);
        var lien = Url.Action(nameof(Reinitialiser), "MotDePasse",
            new { userId = compte.Id, token }, Request.Scheme)!;

        TempData["LienReinitialisation"] = lien;
        TempData["LienUtilisateur"] = $"{compte.Prenom} {compte.Nom} ({compte.Email})";
        return RedirectToLocal(returnUrl);
    }

    private IActionResult RedirectToLocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");

    // ÉTAPE 44 : formulaire public de réinitialisation
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Reinitialiser(string? userId, string? token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
        {
            TempData["ResetErreur"] = textes["InvalidResetLink"].Value;
            return RedirectToAction("Login", "Account");
        }

        var compte = await users.FindByIdAsync(userId);
        if (compte == null || !compte.EstActif)
        {
            TempData["ResetErreur"] = textes["InvalidResetLink"].Value;
            return RedirectToAction("Login", "Account");
        }

        ViewData["UserId"] = userId;
        ViewData["Token"] = token;
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    [AllowAnonymous]
    public async Task<IActionResult> Reinitialiser(
        [FromForm] string? userId, [FromForm] string? token,
        [FromForm] string? nouveau, [FromForm] string? confirmation)
    {
        IActionResult Echec(string cle)
        {
            ModelState.Clear();
            ModelState.AddModelError("", textes[cle].Value);
            ViewData["UserId"] = userId;
            ViewData["Token"] = token;
            return View();
        }

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
            return Echec("InvalidResetLink");

        var compte = await users.FindByIdAsync(userId);
        if (compte == null || !compte.EstActif)
            return Echec("InvalidResetLink");

        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(nouveau) || nouveau.Length > 128)
            return Echec("Rules");

        if (nouveau != confirmation) return Echec("Mismatch");

        var resultat = await users.ResetPasswordAsync(compte, token, nouveau);
        if (!resultat.Succeeded)
        {
            var codes = resultat.Errors.Select(e => e.Code).ToList();
            if (codes.Contains("InvalidToken")) return Echec("InvalidResetLink");
            return Echec(codes.Any(c => c.StartsWith("Password")) ? "Rules" : "Error");
        }

        TempData["ResetOK"] = textes["ResetSuccess"].Value;
        return RedirectToAction("Login", "Account");
    }
}