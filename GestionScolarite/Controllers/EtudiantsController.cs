using GestionScolarite;
using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Authorization;
namespace GestionScolarite.Controllers;

[Authorize(Roles = "Admin")]
public class EtudiantsController : Controller
{
    private readonly IStringLocalizer<InscriptionsController> Messages;
    private readonly ScolariteContext _context;
    private readonly TranslationService _traductions;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public EtudiantsController(ScolariteContext context, TranslationService traductions,
        IStringLocalizer<SharedResource> localizer, IStringLocalizer<InscriptionsController> messages)
    {
        Messages = messages;
        _context = context;
        _traductions = traductions;
        _localizer = localizer;
    }

    // Charger les relations utilisées par les vues de consultation.
    private IQueryable<Etudiant> Lecture() =>
        _context.Etudiants.AsNoTracking().Include(x => x.Filiere);

    public async Task<IActionResult> Index()
    {
        var liste = await Lecture().OrderBy(x => x.EtudiantId).ToListAsync();
        await _traductions.TraduireFilieresAsync(liste.Select(x => x.Filiere));
        return View(liste);
    }

    public Task<IActionResult> Details(int? id) => Afficher(id, "Details");
    public Task<IActionResult> Delete(int? id) => Afficher(id, "Delete");

    private async Task<IActionResult> Afficher(int? id, string vue)
    {
        if (id == null) return NotFound();
        var requete = Lecture();
        var element = await requete.FirstOrDefaultAsync(x => x.EtudiantId == id);
        if (element == null) return NotFound();
        await _traductions.TraduireFilieresAsync(new[] { element.Filiere });
        return View(vue, element);
    }

    private async Task<IActionResult> Formulaire(Etudiant element, string vue)
    {
        ViewData["FiliereId"] = await _traductions.GetFilieresSelectListAsync(element.FiliereId);
        return View(vue, element);
    }

    public Task<IActionResult> Create() => Formulaire(new Etudiant(), "Create");

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var element = await _context.Etudiants.AsNoTracking()
            .FirstOrDefaultAsync(x => x.EtudiantId == id);
        if (element == null) return NotFound();
        return await Formulaire(element, "Edit");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create([Bind("Nom,Prenom,Email,DateNaissance,Telephone,FiliereId")] Etudiant element)
        => Enregistrer(element, false);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, [Bind("EtudiantId,Nom,Prenom,Email,DateNaissance,Telephone,FiliereId")] Etudiant element)
    {
        if (id != element.EtudiantId) return BadRequest();
        return await Enregistrer(element, true);
    }

    private async Task<IActionResult> Enregistrer(Etudiant saisie, bool modification)
    {
        var vue = modification ? "Edit" : "Create";
        // Le formulaire transmet la clé étrangère uniquement.
        ModelState.Remove("Filiere");
        if (!await _context.Filieres.AnyAsync(f => f.FiliereId == saisie.FiliereId))
            ModelState.AddModelError("FiliereId", _localizer["SelectProgram"].Value);
        if (!ModelState.IsValid) return await Formulaire(saisie, vue);

        bool affecter = !modification;
        Etudiant cible;
        if (modification)
        {
            var existant = await _context.Etudiants
                .FirstOrDefaultAsync(x => x.EtudiantId == saisie.EtudiantId);
            if (existant == null) return NotFound();
            affecter = existant.FiliereId != saisie.FiliereId;
            cible = existant;
        }
        else
        {
            cible = new Etudiant();
            _context.Etudiants.Add(cible);
        }

        // Copier seulement les champs autorisés.
        cible.Nom = saisie.Nom;
        cible.Prenom = saisie.Prenom;
        cible.Email = saisie.Email;
        cible.DateNaissance = saisie.DateNaissance;
        cible.Telephone = saisie.Telephone;
        cible.FiliereId = saisie.FiliereId;

        try
        {
            // AJOUTÉ : valider ensemble la fiche et ses inscriptions.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            await _context.SaveChangesAsync();
            if (affecter)
                await InscriptionService.CompleterAsync(_context, etudiant: cible.EtudiantId);
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 or 547 })
        {
            ModelState.AddModelError("", _localizer[ex.InnerException is SqlException { Number: 547 } ? "SelectProgram" : "DuplicateEmail"].Value);
            return await Formulaire(saisie, vue);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        if (id == null) return NotFound();
        var element = await _context.Etudiants.FindAsync(id.Value);
        if (element == null) return NotFound();
        if (await _context.InscriptionModules.AnyAsync(i => i.EtudiantId == id))
        {
            TempData["InscriptionAlerte"] = Messages["Locked"].Value;
            return RedirectToAction("Index", "Inscriptions");
        }
        _context.Etudiants.Remove(element);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            TempData["InscriptionAlerte"] = Messages["Locked"].Value;
            return RedirectToAction("Index", "Inscriptions");
        }
        return RedirectToAction(nameof(Index));
    }
}
