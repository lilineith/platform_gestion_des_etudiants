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
[Microsoft.AspNetCore.Authorization.Authorize(Roles="Admin,Enseignant")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class GroupeController(ScolariteContext db, TranslationService traduction,
    IStringLocalizer<SaisieGroupe> t) : Controller
{
    private IQueryable<EnseignantModule> MesLiens()
    {
        var uid = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return db.EnseignantModules.Where(a => uid != null && a.Enseignant.UserId == uid);
    }

    // Contrôle des paramètres réels des actions GET et POST avant toute lecture du groupe.
    public override async Task OnActionExecutionAsync(
        Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context,
        Microsoft.AspNetCore.Mvc.Filters.ActionExecutionDelegate next)
    {
        if (!User.IsInRole("Admin"))
        {
            var users = HttpContext.RequestServices.GetRequiredService<
                Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var compte = await users.GetUserAsync(User);
            if (compte == null || !compte.EstActif || !await users.IsInRoleAsync(compte,"Enseignant"))
            { context.Result = Forbid(); return; }
            var args = context.ActionArguments;
            var annee = args.TryGetValue("annee",out var valeur) && valeur is string a ? a : InscriptionService.Annee;
            int module = args.TryGetValue("moduleId",out var m) && m is int mi ? mi : 0;
            int filiere = args.TryGetValue("filiereId",out var f) && f is int fi ? fi : 0;
            if (module != 0 && !await MesLiens().AnyAsync(x => x.AnneeUniversitaire == annee
                && x.ModuleId == module && x.Module.FiliereId == filiere))
            { context.Result = Forbid(); return; }
            if (HttpMethods.IsPost(Request.Method) && (module <= 0 || !ModelState.IsValid))
            { context.Result = BadRequest(); return; }
        }
        await next();
    }

    protected async Task<SaisieGroupe> Charger(int filiereId, int moduleId, string? annee, string? seance = null)
    {
        var g = new SaisieGroupe { FiliereId = filiereId, Seance = seance ?? "" };
        var admin = User.IsInRole("Admin");
        g.Annees = admin
            ? await db.InscriptionModules.Select(i => i.AnneeUniversitaire).Distinct().ToListAsync()
            : await MesLiens().Select(i => i.AnneeUniversitaire).Distinct().ToListAsync();
        if (!g.Annees.Contains(InscriptionService.Annee)) g.Annees.Add(InscriptionService.Annee);
        g.Annees = g.Annees.OrderByDescending(x => x).ToList();
        if (annee != null && !g.Annees.Contains(annee)) return g;
        g.Annee = annee ?? InscriptionService.Annee;
        var accessibles = db.Modules.AsNoTracking();
        g.Filieres = (await traduction.GetFilieresSelectListAsync()).ToList();
        if (!admin)
        {
            var ids = MesLiens().Where(x => x.AnneeUniversitaire == g.Annee).Select(x=>x.ModuleId);
            accessibles = accessibles.Where(m => ids.Contains(m.ModuleId));
            var filieres = await accessibles.Select(m=>m.FiliereId).Distinct().ToListAsync();
            g.Filieres.RemoveAll(f => !int.TryParse(f.Value,out var id) || !filieres.Contains(id));
        }
        var modules = await accessibles.Include(m => m.Filiere)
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
        if (!User.IsInRole("Admin") && !await MesLiens().AnyAsync(x =>
            x.ModuleId == g.ModuleId && x.AnneeUniversitaire == g.Annee)) return Forbid();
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
