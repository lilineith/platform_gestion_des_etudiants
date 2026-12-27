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
            return RedirectToAction("Login","Account");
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
}
