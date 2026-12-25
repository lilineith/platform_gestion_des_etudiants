using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using System.Globalization;

namespace GestionScolarite.Controllers;

// Modèle d'affichage uniquement. Aucune nouvelle table.
public sealed class SaisieGroupe
{
    public int FiliereId { get; set; }
    public int ModuleId { get; set; }
    public string Annee { get; set; } = InscriptionService.Annee;
    public string Seance { get; set; } = "";
    public List<SelectListItem> Filieres { get; set; } = [];
    public List<SelectListItem> Modules { get; set; } = [];
    public List<string> Annees { get; set; } = [];
    public List<InscriptionModule> Lignes { get; set; } = [];
    public List<SuiviPresence> Historique { get; set; } = [];
    public Dictionary<int,string> Moyennes { get; set; } = [];
    public Dictionary<int,SuiviEvaluation> Notes { get; set; } = [];
    public Dictionary<int,SuiviPresence> Appels { get; set; } = [];
    public static string Nombre(decimal? n) => n?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";
    public static readonly string[] Statuts = ["Inscrit","Validé","Non validé","Rattrapage"];
    public static readonly string[] Etats = ["P","A","J"];
}

// Les deux contrôleurs relisent toujours le groupe depuis SQL Server.
public abstract class GroupeController(ScolariteContext db, TranslationService traduction,
    IStringLocalizer<SaisieGroupe> t) : Controller
{
    protected async Task<SaisieGroupe> Charger(int filiereId, int moduleId, string? annee, string? seance = null)
    {
        var g = new SaisieGroupe { FiliereId = filiereId, Seance = seance ?? "" };
        g.Annees = await db.InscriptionModules.Select(i => i.AnneeUniversitaire).Distinct().ToListAsync();
        if (!g.Annees.Contains(InscriptionService.Annee)) g.Annees.Add(InscriptionService.Annee);
        g.Annees = g.Annees.OrderByDescending(x => x).ToList();
        if (annee != null && g.Annees.Contains(annee)) g.Annee = annee;
        g.Filieres = (await traduction.GetFilieresSelectListAsync()).ToList();
        var modules = await db.Modules.AsNoTracking().Include(m => m.Filiere)
            .Where(m => m.FiliereId == filiereId).ToListAsync();
        await traduction.TraduireModulesAsync(modules);
        g.Modules = modules.OrderBy(m => m.Intitule)
            .Select(m => new SelectListItem(m.Intitule, m.ModuleId.ToString())).ToList();
        if (!modules.Any(m => m.ModuleId == moduleId)) return g;
        g.ModuleId = moduleId;
        g.Lignes = await db.InscriptionModules.Include(i => i.Etudiant)
            .Where(i => i.ModuleId == moduleId && i.AnneeUniversitaire == g.Annee
                && i.Module.FiliereId == filiereId && i.Etudiant.FiliereId == filiereId)
            .OrderBy(i => i.Etudiant.Nom).ThenBy(i => i.Etudiant.Prenom).ThenBy(i => i.InscriptionId).ToListAsync();
        return g;
    }

    protected async Task<IActionResult> Sauver(SaisieGroupe g)
    {
        if (!ModelState.IsValid) return View("Index",g);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", t["Conflict"].Value);
            return View("Index",g);
        }
        TempData["SaisieOK"] = t["Saved"].Value;
        return RedirectToAction("Index",new { g.FiliereId,g.ModuleId,g.Annee,g.Seance });
    }
}
