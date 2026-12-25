using System.Globalization;
using System.Text.RegularExpressions;
using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Authorization;
namespace GestionScolarite.Controllers;

[Authorize(Roles = "Admin")]
public class InscriptionsController(
    ScolariteContext db, TranslationService traductions,
    IStringLocalizer<InscriptionsController> textes) : Controller
{
    // AJOUTÉ : conserver les valeurs SQL quelle que soit la langue d'affichage.
    private static readonly string[] Statuts = ["Inscrit", "Validé", "Non validé", "Rattrapage"];

    // MODIFIÉ : traduire uniquement les données de consultation sans suivi EF.
    private async Task<List<InscriptionModule>> Lire(int? id = null)
    {
        var liste = await db.InscriptionModules.AsNoTracking()
            .Include(i => i.Etudiant).ThenInclude(e => e.Filiere)
            .Include(i => i.Module).ThenInclude(m => m.Filiere)
            .Where(i => id == null || i.InscriptionId == id)
            .OrderByDescending(i => i.InscriptionId).ToListAsync();
        await traductions.TraduireModulesAsync(liste.Select(i => i.Module));
        await traductions.TraduireFilieresAsync(liste.Select(i => i.Etudiant.Filiere));
        return liste;
    }

    // AJOUTÉ : compléter les dossiers existants sur demande explicite.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Synchroniser()
    {
        var total = await InscriptionService.CompleterAsync(db);
        TempData["Total"] = total;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Index() => View(await Lire());

    [HttpGet]
    public Task<IActionResult> Details(int id) => Afficher(id, "Details");

    [HttpGet]
    public Task<IActionResult> Delete(int id) => Afficher(id, "Delete");

    private async Task<IActionResult> Afficher(int id, string vue)
    {
        var ligne = (await Lire(id)).SingleOrDefault();
        if (ligne == null) return NotFound();
        return View(vue, ligne);
    }

    // AJOUTÉ : fournir les noms et les filières pour le filtrage dans la vue.
    private async Task<IActionResult> Formulaire(InscriptionModule ligne, string vue)
    {
        var etudiants = await db.Etudiants.AsNoTracking().Include(e => e.Filiere)
            .OrderBy(e => e.Nom).ThenBy(e => e.Prenom).ToListAsync();
        var modules = await db.Modules.AsNoTracking().Include(m => m.Filiere).ToListAsync();
        await traductions.TraduireFilieresAsync(etudiants.Select(e => e.Filiere));
        await traductions.TraduireModulesAsync(modules);
        ViewData["Etudiants"] = etudiants;
        ViewData["Modules"] = modules.OrderBy(m => m.Intitule).ToList();
        ViewData["Statuts"] = Statuts;
        return View(vue, ligne);
    }

    [HttpGet]
    public Task<IActionResult> Create() => Formulaire(new InscriptionModule { AnneeUniversitaire = InscriptionService.Annee }, "Create");

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var ligne = await db.InscriptionModules.AsNoTracking()
            .SingleOrDefaultAsync(i => i.InscriptionId == id);
        if (ligne == null) return NotFound();
        return await Formulaire(ligne, "Edit");
    }

    // MODIFIÉ : la date et les propriétés de navigation ne sont jamais saisies.
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create([Bind("EtudiantId,ModuleId,AnneeUniversitaire,Statut")]
        InscriptionModule saisie, string? noteTexte) => Sauver(saisie, noteTexte, false);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Edit(int id,
        [Bind("InscriptionId,EtudiantId,ModuleId,AnneeUniversitaire,Statut")]
        InscriptionModule saisie, string? noteTexte)
    {
        if (id <= 0 || id != saisie.InscriptionId)
            return Task.FromResult<IActionResult>(BadRequest());
        return Sauver(saisie, noteTexte, true);
    }

    private async Task<IActionResult> Sauver(InscriptionModule ligne, string? noteTexte, bool edit)
    {
        string vue = edit ? "Edit" : "Create";
        ModelState.Remove(nameof(InscriptionModule.Etudiant));
        ModelState.Remove(nameof(InscriptionModule.Module));
        ViewData["NoteSaisie"] = noteTexte ?? "";
        void Erreur(string champ, string cle)
        {
            ModelState.Remove(champ);
            ModelState.AddModelError(champ, textes[cle].Value);
        }

        // AJOUTÉ : vérifier la filière côté serveur même si le formulaire a été modifié.
        var filiere = await db.Etudiants.Where(e => e.EtudiantId == ligne.EtudiantId)
            .Select(e => (int?)e.FiliereId).SingleOrDefaultAsync();
        if (filiere == null) Erreur("EtudiantId", "SelectStudent");
        else if (!edit && !await db.Modules.AnyAsync(m => m.ModuleId == ligne.ModuleId && m.FiliereId == filiere))
            Erreur("ModuleId", "WrongModule");

        var annee = ligne.AnneeUniversitaire ?? "";
        if (!Regex.IsMatch(annee, @"^[0-9]{4}-[0-9]{4}\z") ||
            int.Parse(annee[..4]) + 1 != int.Parse(annee[5..]))
            Erreur("AnneeUniversitaire", "YearError");

        if (!Statuts.Contains(ligne.Statut)) Erreur("Statut", "StatusError");

        // AJOUTÉ : une note vide reste NULL. Accepter 12,50 ou 12.50.
        var valeur = (noteTexte ?? "").Trim().Replace(',', '.').Replace('٫', '.');
        if (valeur.Length > 0)
        {
            if (Regex.IsMatch(valeur, @"^[0-9]{1,2}(\.[0-9]{1,2})?\z") &&
                decimal.TryParse(valeur, NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var note) && note <= 20)
                ligne.Note = note;
            else Erreur("noteTexte", "GradeError");
        }

        // AJOUTÉ : exclure la ligne en cours lors de la modification.
        if (ModelState.IsValid && await db.InscriptionModules.AnyAsync(i =>
            i.InscriptionId != ligne.InscriptionId && i.EtudiantId == ligne.EtudiantId &&
            i.ModuleId == ligne.ModuleId && i.AnneeUniversitaire == annee))
            Erreur("", "Duplicate");

        if (!ModelState.IsValid) return await Formulaire(ligne, vue);

        if (edit)
        {
            var cible = await db.InscriptionModules.FindAsync(ligne.InscriptionId);
            if (cible == null) return NotFound();
            // Une note ne doit jamais être transférée à un autre étudiant.
            if (cible.EtudiantId != ligne.EtudiantId || cible.ModuleId != ligne.ModuleId ||
                cible.AnneeUniversitaire != annee) return BadRequest();
            // Un ancien formulaire sans noteTexte ne doit jamais effacer une note.
            var champs = await Request.ReadFormAsync();
            if (champs.ContainsKey("noteTexte"))
                cible.Note = ligne.Note;
            cible.Statut = ligne.Statut;
        }
        else
        {
            ligne.DateInscription = DateOnly.FromDateTime(DateTime.Today);
            db.InscriptionModules.Add(ligne);
        }

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return NotFound(); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 or 547 })
        {
            // La contrainte SQL protège également contre deux envois simultanés.
            Erreur("", ex.InnerException is SqlException { Number: 547 } ? "Check" : "Duplicate");
            return await Formulaire(ligne, vue);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var ligne = await db.InscriptionModules.FindAsync(id);
        if (ligne == null) return NotFound();
        if (ligne.Note != null || ligne.Statut != "Inscrit" || ligne.AnneeUniversitaire == InscriptionService.Annee)
        {
            TempData["InscriptionAlerte"] = textes["Protected"].Value;
            return RedirectToAction(nameof(Index));
        }
        db.InscriptionModules.Remove(ligne);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return NotFound(); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            TempData["InscriptionAlerte"] = textes["Protected"].Value;
        }
        return RedirectToAction(nameof(Index));
    }
}
