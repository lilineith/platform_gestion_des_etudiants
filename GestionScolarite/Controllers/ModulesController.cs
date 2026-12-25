using System.Globalization;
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

public class ModulesController : Controller
{
    private readonly IStringLocalizer<InscriptionsController> Messages;
    private readonly ScolariteContext _context;
    private readonly TranslationService _traductions;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public ModulesController(ScolariteContext context, TranslationService traductions,
        IStringLocalizer<SharedResource> localizer, IStringLocalizer<InscriptionsController> messages)
    {
        Messages = messages;
        _context = context;
        _traductions = traductions;
        _localizer = localizer;
    }

    // Charger les relations utilisées par les vues de consultation.
    private IQueryable<Module> Lecture() =>
        _context.Modules.AsNoTracking().Include(x => x.Filiere);

    public async Task<IActionResult> Index()
    {
        var liste = await Lecture().OrderBy(x => x.ModuleId).ToListAsync();
        await _traductions.TraduireModulesAsync(liste);
        return View(liste);
    }

    public Task<IActionResult> Details(int? id) => Afficher(id, "Details");
    public Task<IActionResult> Delete(int? id) => Afficher(id, "Delete");

    private async Task<IActionResult> Afficher(int? id, string vue)
    {
        if (id == null) return NotFound();
        var requete = Lecture();
        var element = await requete.FirstOrDefaultAsync(x => x.ModuleId == id);
        if (element == null) return NotFound();
        await _traductions.TraduireModulesAsync(new[] { element });
        return View(vue, element);
    }

    private async Task<IActionResult> Formulaire(Module element, string vue)
    {
        ViewData["FiliereId"] = await _traductions.GetFilieresSelectListAsync(element.FiliereId);
        // Chaque champ de traduction reste indépendant du texte d'origine.
        foreach (var t in element.ModuleTraductions)
            ViewData["trad_" + TranslationService.CultureInterface(t.Langue)] = t.Intitule;
        return View(vue, element);
    }

    public Task<IActionResult> Create() => Formulaire(new Module(), "Create");

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var element = await _context.Modules.AsNoTracking().Include(x => x.ModuleTraductions)
            .FirstOrDefaultAsync(x => x.ModuleId == id);
        if (element == null) return NotFound();
        return await Formulaire(element, "Edit");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create([Bind("Intitule,Coefficient,FiliereId")] Module element)
        => Enregistrer(element, false);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, [Bind("ModuleId,Intitule,Coefficient,FiliereId")] Module element)
    {
        if (id != element.ModuleId) return BadRequest();
        return await Enregistrer(element, true);
    }

    private async Task<IActionResult> Enregistrer(Module saisie, bool modification)
    {
        var vue = modification ? "Edit" : "Create";
        // Le formulaire transmet la clé étrangère uniquement.
        ModelState.Remove("Filiere");
        if (!await _context.Filieres.AnyAsync(f => f.FiliereId == saisie.FiliereId))
            ModelState.AddModelError("FiliereId", _localizer["SelectProgram"].Value);
        // Accepter 2,50 et 2.50 sans interpréter la virgule comme séparateur de milliers.
        var formulaire = await Request.ReadFormAsync();
        var brut = formulaire["Coefficient"].ToString();
        ModelState.Remove("Coefficient");
        if (!decimal.TryParse(brut.Trim().Replace(',', '.').Replace('٫', '.'),
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out var coefficient) ||
            coefficient < -999.99m || coefficient > 999.99m ||
            decimal.Round(coefficient, 2) != coefficient)
        {
            // Conserver la saisie uniquement si le coefficient est invalide.
            ModelState.SetModelValue("Coefficient", brut, brut);
            ModelState.AddModelError("Coefficient", _localizer["InvalidNumber"].Value);
        }
        else
            saisie.Coefficient = coefficient;
        var textes = new Dictionary<string, string>();
        foreach (var langue in new[] { "fr-FR", "en-US", "ar-MA" })
        {
            // Un champ absent ne modifie jamais une traduction existante.
            var champ = "trad_" + langue;
            if (!formulaire.TryGetValue(champ, out var valeur)) continue;
            var texte = valeur.ToString().Trim();
            ViewData[champ] = texte;
            if (texte.Length > 100) ModelState.AddModelError("", _localizer["Error"].Value);
            textes[TranslationService.CodeSql(langue)] = texte;
        }
        if (!ModelState.IsValid) return await Formulaire(saisie, vue);

        bool affecter = !modification;
        Module cible;
        if (modification)
        {
            var existant = await _context.Modules.Include(x => x.ModuleTraductions)
                .FirstOrDefaultAsync(x => x.ModuleId == saisie.ModuleId);
            if (existant == null) return NotFound();
            affecter = existant.FiliereId != saisie.FiliereId;
            // Ne pas déplacer un module qui possède déjà un historique.
            if (affecter && await _context.InscriptionModules.AnyAsync(i => i.ModuleId == existant.ModuleId))
            {
                ModelState.AddModelError("", Messages["Locked"].Value);
                return await Formulaire(saisie, vue);
            }
            cible = existant;
        }
        else
        {
            cible = new Module();
            _context.Modules.Add(cible);
        }

        // Copier seulement les champs autorisés.
        cible.Intitule = saisie.Intitule;
        cible.Coefficient = saisie.Coefficient;
        cible.FiliereId = saisie.FiliereId;

        // Un champ vidé retire la traduction de cette langue et rétablit le nom original.
        foreach (var (langue, texte) in textes)
        {
            var ligne = cible.ModuleTraductions.FirstOrDefault(t => string.Equals(t.Langue, langue, StringComparison.OrdinalIgnoreCase));
            if (texte.Length == 0)
            {
                if (ligne != null) _context.ModuleTraductions.Remove(ligne);
            }
            else if (ligne == null)
                cible.ModuleTraductions.Add(new ModuleTraduction { Langue = langue, Intitule = texte });
            else
                ligne.Intitule = texte;
        }

        try
        {
            // AJOUTÉ : valider ensemble la fiche et ses inscriptions.
            await using var transaction = await _context.Database.BeginTransactionAsync();
            await _context.SaveChangesAsync();
            if (affecter)
                await InscriptionService.CompleterAsync(_context, module: cible.ModuleId);
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 or 547 })
        {
            ModelState.AddModelError("", _localizer["Error"].Value);
            return await Formulaire(saisie, vue);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        if (id == null) return NotFound();
        var element = await _context.Modules.FindAsync(id.Value);
        if (element == null) return NotFound();
        if (await _context.InscriptionModules.AnyAsync(i => i.ModuleId == id))
        {
            TempData["InscriptionAlerte"] = Messages["Locked"].Value;
            return RedirectToAction("Index", "Inscriptions");
        }
        await _context.Entry(element).Collection(x => x.ModuleTraductions).LoadAsync();
        _context.ModuleTraductions.RemoveRange(element.ModuleTraductions);
        _context.Modules.Remove(element);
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
