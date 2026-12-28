using GestionScolarite.Data;
using GestionScolarite.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace GestionScolarite.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ScolariteContext _context;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        IStringLocalizer<SharedResource> localizer,
        ScolariteContext context)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _localizer = localizer;
        _context = context;
    }

    // GET: Account/Login
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    // POST: Account/Login
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(
        LoginViewModel model,
        string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());

        if (user != null && user.EstActif)
        {
            var result = await _signInManager.PasswordSignInAsync(
                user,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                if (Url.IsLocalUrl(returnUrl))
                {
                    return LocalRedirect(returnUrl!);
                }

                return RedirectToAction("Index", "Home");
            }
        }

        ModelState.AddModelError(string.Empty, _localizer["InvalidLogin"].Value);
        return View(model);
    }

    // POST: Account/Logout
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    // GET: Account/AccessDenied
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }

    // ============================================================
    // ÉTAPE 43 : Profil utilisateur
    // ============================================================

    // GET: Account/Profil
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Profil()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return Challenge();
        }

        var etudiant = await _context.Etudiants
            .Include(e => e.Filiere)
            .FirstOrDefaultAsync(e => e.UserId == user.Id);

        var enseignant = await _context.Enseignants
            .FirstOrDefaultAsync(e => e.UserId == user.Id);

        var model = new ProfilViewModel 
        {
            Nom = user.Nom,
            Prenom = user.Prenom,
            Email = user.Email ?? string.Empty,
            Telephone = etudiant?.Telephone ?? user.PhoneNumber
        };

        await RemplirInfosLectureSeuleAsync(model, user, etudiant, enseignant);

        return View(model);
    }

    // POST: Account/Profil
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profil(ProfilViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return Challenge();
        }

        var etudiant = await _context.Etudiants
            .Include(e => e.Filiere)
            .FirstOrDefaultAsync(e => e.UserId == user.Id);

        var enseignant = await _context.Enseignants
            .FirstOrDefaultAsync(e => e.UserId == user.Id);

        if (!ModelState.IsValid)
        {
            await RemplirInfosLectureSeuleAsync(model, user, etudiant, enseignant);
            return View(model);
        }

        var newEmail = model.Email.Trim();
        var oldEmail = user.Email ?? string.Empty;

        // Vérifier l'unicité de l'email dans Identity
        if (!string.Equals(oldEmail, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            var existingUser = await _userManager.FindByEmailAsync(newEmail);
            if (existingUser != null && existingUser.Id != user.Id)
            {
                ModelState.AddModelError(nameof(model.Email), _localizer["EmailAlreadyUsed"].Value);
            }
        }

        // Vérifier l'unicité de l'email dans Etudiant
        if (etudiant != null && !string.Equals(etudiant.Email, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            bool emailTakenByStudent = await _context.Etudiants
                .AnyAsync(e => e.Email == newEmail && e.EtudiantId != etudiant.EtudiantId);

            if (emailTakenByStudent)
            {
                ModelState.AddModelError(nameof(model.Email), _localizer["EmailAlreadyUsed"].Value);
            }
        }

        if (!ModelState.IsValid)
        {
            await RemplirInfosLectureSeuleAsync(model, user, etudiant, enseignant);
            return View(model);
        }

        // Mise à jour des champs autorisés d'ApplicationUser
        user.Nom = model.Nom.Trim();
        user.Prenom = model.Prenom.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(model.Telephone) ? null : model.Telephone.Trim();

        if (!string.Equals(oldEmail, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            var setEmailResult = await _userManager.SetEmailAsync(user, newEmail);
            if (!setEmailResult.Succeeded)
            {
                foreach (var error in setEmailResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                await RemplirInfosLectureSeuleAsync(model, user, etudiant, enseignant);
                return View(model);
            }

            // Si le UserName était l'email, on le synchronise
            var oldUserName = user.UserName ?? string.Empty;
            if (string.Equals(oldUserName, oldEmail, StringComparison.OrdinalIgnoreCase))
            {
                await _userManager.SetUserNameAsync(user, newEmail);
            }
        }

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            foreach (var error in updateResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            await RemplirInfosLectureSeuleAsync(model, user, etudiant, enseignant);
            return View(model);
        }

        // Mise à jour de la fiche Etudiant liée (sans toucher FiliereId ni inscriptions)
        if (etudiant != null)
        {
            etudiant.Nom = user.Nom;
            etudiant.Prenom = user.Prenom;
            etudiant.Email = user.Email!;
            etudiant.Telephone = string.IsNullOrWhiteSpace(model.Telephone) ? null : model.Telephone.Trim();

            await _context.SaveChangesAsync();
        }

        // Rafraîchir le cookie de session (utile si l'email/UserName a changé)
        await _signInManager.RefreshSignInAsync(user);

        TempData["ProfilSuccess"] = _localizer["ProfileUpdated"].Value;
        return RedirectToAction(nameof(Profil));
    }

    private async Task RemplirInfosLectureSeuleAsync(
        ProfilViewModel model,
        ApplicationUser user,
        Etudiant? etudiant,
        Enseignant? enseignant)
    {
        model.EstActif = user.EstActif;
        model.DateCreation = user.DateCreation;

        model.EstEtudiant = await _userManager.IsInRoleAsync(user, "Etudiant");
        model.EstEnseignant = await _userManager.IsInRoleAsync(user, "Enseignant");

        if (await _userManager.IsInRoleAsync(user, "Admin"))
        {
            model.Role = "Admin";
        }
        else if (model.EstEnseignant)
        {
            model.Role = "Enseignant";
        }
        else if (model.EstEtudiant)
        {
            model.Role = "Etudiant";
        }

        if (etudiant != null)
        {
            model.FiliereNom = etudiant.Filiere?.Nom;
            if (string.IsNullOrEmpty(model.Telephone))
            {
                model.Telephone = etudiant.Telephone;
            }
        }

        if (enseignant != null)
        {
            model.Specialite = enseignant.Specialite;
        }
    }
}