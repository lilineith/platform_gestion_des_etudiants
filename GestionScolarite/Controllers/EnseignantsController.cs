using GestionScolarite.Data;
using GestionScolarite.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Data.SqlClient;

namespace GestionScolarite.Controllers;

[Authorize(Roles = "Admin")]
[AutoValidateAntiforgeryToken]
public class EnseignantsController(
    ApplicationDbContext db, ScolariteContext ecole,
    UserManager<ApplicationUser> comptes,
    IStringLocalizer<EnseignantsController> textes,
    ILogger<EnseignantsController> log) : Controller
{
    // Les deux contextes utilisent ScolariteDb. Toutes les écritures
    // utilisent la connexion d'Identity pour partager la même transaction.
    private IQueryable<EnseignantViewModel> Liste() =>
        db.Database.SqlQuery<EnseignantViewModel>($"""
            SELECT e.EnseignantId, e.Specialite, u.Nom, u.Prenom, u.Email,
                   u.PhoneNumber AS Telephone, u.EstActif, u.ConcurrencyStamp AS [Version],
                   CAST(NULL AS nvarchar(1)) AS [Password],
                   CAST(NULL AS nvarchar(1)) AS Confirmation
            FROM dbo.Enseignant AS e
            JOIN dbo.AspNetUsers AS u ON e.UserId = u.Id
            """);

    [HttpGet]
    public async Task<IActionResult> Index() =>
        View(await Liste().OrderBy(x => x.Nom).ThenBy(x => x.Prenom).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Details(int id) => await Afficher(id, "Details");
    [HttpGet]
    public async Task<IActionResult> Edit(int id) => await Afficher(id, "Edit");

    private async Task<IActionResult> Afficher(int id, string vue)
    {
        var fiche = await Liste().SingleOrDefaultAsync(x => x.EnseignantId == id);
        if (fiche == null) return NotFound();
        return View(vue, fiche);
    }

    [HttpGet]
    public IActionResult Create() => View(new EnseignantViewModel());

    [HttpPost]
    public Task<IActionResult> Create([Bind("Nom,Prenom,Email,Telephone,Specialite,Password,Confirmation")] EnseignantViewModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Password) || m.Password != m.Confirmation)
            ModelState.AddModelError("", textes["Mismatch"].Value);
        return Enregistrer(m, true);
    }

    [HttpPost]
    public Task<IActionResult> Edit(int id, [Bind("EnseignantId,Nom,Prenom,Email,Telephone,Specialite,Version")] EnseignantViewModel m)
    {
        if (id <= 0 || id != m.EnseignantId) return Task.FromResult<IActionResult>(BadRequest());
        return Enregistrer(m, false);
    }

    private async Task<ApplicationUser?> Compte(int id)
    {
        var lien = await ecole.Enseignants.AsNoTracking().SingleOrDefaultAsync(x => x.EnseignantId == id);
        if (lien == null) return null;
        var u = await comptes.FindByIdAsync(lien.UserId);
        if (u == null || await comptes.IsInRoleAsync(u, "Admin")
            || !await comptes.IsInRoleAsync(u, "Enseignant")) return null;
        return u;
    }

    private async Task<IActionResult> Enregistrer(EnseignantViewModel m, bool ajout)
    {
        IActionResult Retour(string? cle = null)
        {
            if (cle != null) ModelState.AddModelError("", textes[cle].Value);
            m.Password = m.Confirmation = null;
            return View(ajout ? "Create" : "Edit", m);
        }
        if (!ModelState.IsValid) return Retour("Invalid");
        var u = ajout ? new ApplicationUser { EstActif = true } : await Compte(m.EnseignantId);
        if (u == null) return NotFound();
        if (!ajout && (m.Version == null || m.Version != u.ConcurrencyStamp)) return Retour("Conflict");
        var email = m.Email.Trim();
        var tel = m.Telephone?.Trim();
        bool changement = u.Email != email || u.PhoneNumber != tel;
        if (u.Email != email) u.EmailConfirmed = false;
        if (u.PhoneNumber != tel) u.PhoneNumberConfirmed = false;
        u.Email = u.UserName = email;
        u.PhoneNumber = tel;
        u.Nom = m.Nom.Trim();
        u.Prenom = m.Prenom.Trim();
        var specialite = m.Specialite.Trim();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var resultat = ajout ? await comptes.CreateAsync(u, m.Password!) : await comptes.UpdateAsync(u);
            if (!resultat.Succeeded)
            {
                foreach (var erreur in resultat.Errors)
                    ModelState.AddModelError("", textes[erreur.Code switch {
                        "DuplicateEmail" or "DuplicateUserName" => "Duplicate",
                        "ConcurrencyFailure" => "Conflict",
                        _ when erreur.Code.StartsWith("Password") => "Rules",
                        _ => "Invalid"
                    }].Value);
                return Retour();
            }
            if (ajout)
            {
                if (!(await comptes.AddToRoleAsync(u, "Enseignant")).Succeeded) return Retour("Failed");
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO dbo.Enseignant (Specialite, UserId) VALUES ({specialite}, {u.Id})");
            }
            else
            {
                if (changement && !(await comptes.UpdateSecurityStampAsync(u)).Succeeded) return Retour("Conflict");
                int lignes = await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE dbo.Enseignant SET Specialite = {specialite} WHERE EnseignantId = {m.EnseignantId} AND UserId = {u.Id}");
                if (lignes != 1) return Retour("Conflict");
            }
            await transaction.CommitAsync();
        }
        catch (Exception ex) when (ex is SqlException or DbUpdateException or InvalidOperationException)
        {
            log.LogError(ex, "Échec de l'enregistrement enseignant {Id}", m.EnseignantId);
            return Retour("Failed");
        }
        TempData["ProfOK"] = textes["Saved"].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Etat(int id, bool? actif, string? version)
    {
        if (actif == null || version == null) return BadRequest();
        var u = await Compte(id);
        if (u == null) return NotFound();
        if (u.ConcurrencyStamp != version) return Conflict(textes["Conflict"].Value);
        u.EstActif = actif.Value;
        // UpdateSecurityStampAsync persiste également EstActif.
        if (!(await comptes.UpdateSecurityStampAsync(u)).Succeeded) return Conflict(textes["Conflict"].Value);
        TempData["ProfOK"] = textes["Saved"].Value;
        return RedirectToAction(nameof(Index));
    }
}
