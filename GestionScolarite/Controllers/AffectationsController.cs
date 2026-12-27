using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Data.SqlClient;

namespace GestionScolarite.Controllers;

public sealed class AffectationsVue
{
    public int Id { get; init; }
    public string Nom { get; init; } = "";
    public bool Gestion { get; init; }
    public bool Actif { get; init; }
    public string Annee { get; init; } = "";
    public List<string> Annees { get; init; } = [];
    public List<Module> Modules { get; init; } = [];
    public HashSet<int> Affectes { get; init; } = [];
}

[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AffectationsController(ScolariteContext db, UserManager<ApplicationUser> users,
    TranslationService trad, IStringLocalizer<AffectationsController> t) : Controller
{
    [Authorize(Roles="Admin"),HttpGet]
    public Task<IActionResult> Index(int id, string? annee) => Page(id,annee,true);

    [Authorize(Roles="Enseignant"),HttpGet]
    public Task<IActionResult> MesModules(string? annee) => Page(0,annee,false);

    private async Task<IActionResult> Page(int id,string? annee,bool gestion)
    {
        var uid = users.GetUserId(User);
        var prof = await db.Enseignants.AsNoTracking().SingleOrDefaultAsync(e =>
            gestion ? e.EnseignantId == id : e.UserId == uid);
        if (prof == null) return NotFound();
        var u = await users.FindByIdAsync(prof.UserId);
        if (u == null || !await users.IsInRoleAsync(u,"Enseignant") || (!gestion && !u.EstActif))
            return Forbid();
        var liens = db.EnseignantModules.Where(a => a.EnseignantId == prof.EnseignantId);
        var annees = await liens.Select(a => a.AnneeUniversitaire).Distinct().ToListAsync();
        if (gestion) annees.AddRange(await db.InscriptionModules.Select(i => i.AnneeUniversitaire).Distinct().ToListAsync());
        annees.Add(InscriptionService.Annee);
        annees = annees.Distinct().OrderByDescending(a => a).ToList();
        annee ??= InscriptionService.Annee;
        if (!annees.Contains(annee)) return BadRequest();
        var ids = await liens.Where(a => a.AnneeUniversitaire == annee).Select(a => a.ModuleId).ToListAsync();
        var modules = await db.Modules.AsNoTracking().Include(m => m.Filiere)
            .Where(m => gestion || ids.Contains(m.ModuleId)).ToListAsync();
        await trad.TraduireModulesAsync(modules);
        return View("Index",new AffectationsVue {
            Id=prof.EnseignantId, Nom=u.Prenom+" "+u.Nom, Gestion=gestion, Actif=u.EstActif,
            Annee=annee, Annees=annees, Affectes=ids.ToHashSet(),
            Modules=modules.OrderBy(m=>m.Filiere.Nom).ThenBy(m=>m.Intitule).ToList()
        });
    }

    [HttpPost,Authorize(Roles="Admin")]
    public async Task<IActionResult> Modifier(int id,int moduleId,string annee,bool? ajouter)
    {
        if (!ModelState.IsValid || ajouter == null || string.IsNullOrWhiteSpace(annee)) return BadRequest();
        var prof = await db.Enseignants.FindAsync(id);
        if (prof == null || !await db.Modules.AnyAsync(m=>m.ModuleId==moduleId)) return NotFound();
        var lien = await db.EnseignantModules.FindAsync(id,moduleId,annee);
        if (ajouter.Value)
        {
            var u = await users.FindByIdAsync(prof.UserId);
            if (u == null || !u.EstActif || !await users.IsInRoleAsync(u,"Enseignant")) return Forbid();
            if (annee != InscriptionService.Annee &&
                !await db.InscriptionModules.AnyAsync(i=>i.AnneeUniversitaire==annee)) return BadRequest();
            if (lien == null) db.EnseignantModules.Add(new EnseignantModule {
                EnseignantId=id, ModuleId=moduleId, AnneeUniversitaire=annee
            });
        }
        else if (lien != null) db.EnseignantModules.Remove(lien);
        try { await db.SaveChangesAsync(); TempData["Lien"]=t["Saved"].Value; }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
            ex.InnerException is SqlException { Number: 2601 or 2627 or 547 })
        { TempData["Lien"]=t["Conflict"].Value; }
        return RedirectToAction(nameof(Index),new {id,annee});
    }
}
