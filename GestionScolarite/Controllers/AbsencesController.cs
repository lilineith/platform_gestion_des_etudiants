using System.Globalization;
using GestionScolarite.Data;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Authorization;
namespace GestionScolarite.Controllers;

[Authorize(Roles = "Admin")]
public class AbsencesController(ScolariteContext contexte, TranslationService service,
    IStringLocalizer<SaisieGroupe> messages) : GroupeController(contexte,service,messages)
{
    private async Task<SaisieGroupe> Appel(int filiereId,int moduleId,string? annee,string? seance)
    {
        var g = await Charger(filiereId,moduleId,annee,seance);
        if (g.Lignes.Count == 0) return g;
        // L'historique reste visible avant la sélection d'une séance.
        g.Historique = await contexte.PresencesSuivi.AsNoTracking()
            .Where(p => contexte.InscriptionModules.Any(i => i.InscriptionId == p.InscriptionId
                && i.AnneeUniversitaire == g.Annee && i.ModuleId == g.ModuleId))
            .OrderByDescending(p => p.Seance).ToListAsync();
        if (string.IsNullOrWhiteSpace(seance) && HttpMethods.IsGet(Request.Method)) return g;
        if (!DateTime.TryParseExact(seance,"yyyy-MM-ddTHH:mm",CultureInfo.InvariantCulture,
            DateTimeStyles.None,out var debut) || debut > DateTime.Now)
        {
            ModelState.AddModelError("",messages["DateError"].Value);
            g.Lignes.Clear();
            return g;
        }
        g.Lignes.RemoveAll(i => i.DateInscription > DateOnly.FromDateTime(debut));
        var ids = g.Lignes.Select(i => i.InscriptionId).ToList();
        if (ids.Count > 0)
            g.Appels = await contexte.PresencesSuivi.Where(p => ids.Contains(p.InscriptionId) && p.Seance == debut)
                .ToDictionaryAsync(p => p.InscriptionId);
        return g;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int filiereId=0,int moduleId=0,string? annee=null,string? seance=null)
        => View(await Appel(filiereId,moduleId,annee,seance));

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Enregistrer(int filiereId,int moduleId,string annee,string seance)
    {
        var g = await Appel(filiereId,moduleId,annee,seance);
        if (!ModelState.IsValid) return View("Index",g);
        if (g.Lignes.Count == 0 || g.Annee != annee) return BadRequest();
        var debut = DateTime.ParseExact(seance,"yyyy-MM-ddTHH:mm",CultureInfo.InvariantCulture);
        var form = await Request.ReadFormAsync();
        foreach (var i in g.Lignes)
        {
            var id = i.InscriptionId;
            var etat = form[$"p{id}"].ToString();
            if (etat == "") continue;
            var p = g.Appels.GetValueOrDefault(id);
            if (etat == "X")
            {
                if (p != null) contexte.PresencesSuivi.Remove(p);
                continue;
            }
            if (!SaisieGroupe.Etats.Contains(etat)) return BadRequest();
            if (p == null) contexte.PresencesSuivi.Add(new SuiviPresence
                { InscriptionId = id, Seance = debut, Etat = etat });
            else p.Etat = etat;
        }
        return await Sauver(g);
    }
}
