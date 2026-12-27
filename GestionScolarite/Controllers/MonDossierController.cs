using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Controllers;

public sealed class DossierPersonnel
{
    public string Nom { get; init; } = "";
    public string Annee { get; init; } = "";
    public List<string> Annees { get; init; } = [];
    public List<InscriptionModule> Lignes { get; init; } = [];
    public Dictionary<int,SuiviEvaluation> Notes { get; init; } = [];
    public List<SuiviPresence> Absences { get; init; } = [];
}

[Authorize(Roles="Etudiant")]
[ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public class MonDossierController(ScolariteContext db,UserManager<ApplicationUser> users,
    TranslationService textes) : Controller
{
    // Seul le compte authentifié détermine la fiche consultable.
    [HttpGet]
    public async Task<IActionResult> Index(string? annee)
    {
        var compte=await users.GetUserAsync(User);
        if (compte == null || !compte.EstActif || !await users.IsInRoleAsync(compte,"Etudiant"))
            return Forbid();
        var fiche=await db.Etudiants.AsNoTracking().SingleOrDefaultAsync(e=>e.UserId==compte.Id);
        if (fiche==null) return Forbid();
        var inscriptions=db.InscriptionModules.AsNoTracking().Where(i=>i.EtudiantId==fiche.EtudiantId);
        var annees=await inscriptions.Select(i=>i.AnneeUniversitaire).Distinct().OrderByDescending(a=>a).ToListAsync();
        annee ??= annees.Contains(InscriptionService.Annee) ? InscriptionService.Annee :
            annees.FirstOrDefault() ?? InscriptionService.Annee;
        if (annees.Count>0 && !annees.Contains(annee)) return BadRequest();
        var lignes=await inscriptions.Where(i=>i.AnneeUniversitaire==annee)
            .Include(i=>i.Module).ThenInclude(m=>m.Filiere).OrderBy(i=>i.ModuleId).ToListAsync();
        await textes.TraduireModulesAsync(lignes.Select(i=>i.Module).ToList());
        var ids=lignes.Select(i=>i.InscriptionId).ToList();
        var dossier=new DossierPersonnel {
            Nom=fiche.Prenom+" "+fiche.Nom, Annee=annee, Annees=annees, Lignes=lignes,
            Notes=await db.EvaluationsSuivi.AsNoTracking().Where(n=>ids.Contains(n.InscriptionId))
                .ToDictionaryAsync(n=>n.InscriptionId),
            Absences=await db.PresencesSuivi.AsNoTracking().Where(a=>ids.Contains(a.InscriptionId)
                && (a.Etat=="A" || a.Etat=="J")).OrderByDescending(a=>a.Seance).ToListAsync()
        };
        return View(dossier);
    }
}
