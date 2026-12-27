using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Storage;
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
    private readonly ApplicationDbContext identite;
    private readonly UserManager<ApplicationUser> users;
    private readonly IStringLocalizer<EtudiantsController> t;
    private readonly IStringLocalizer<InscriptionsController> Messages;
    private readonly ScolariteContext _context;
    private readonly TranslationService _traductions;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public EtudiantsController(ScolariteContext context, TranslationService traductions,
        IStringLocalizer<SharedResource> localizer, IStringLocalizer<InscriptionsController> messages,
        ApplicationDbContext identity, UserManager<ApplicationUser> manager,
        IStringLocalizer<EtudiantsController> textes)
    {
        identite = identity;
        users = manager;
        t = textes;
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
        var ids = liste.Where(x=>x.UserId != null).Select(x=>x.UserId!).ToList();
        ViewData["Comptes"] = await users.Users.AsNoTracking().Where(u=>ids.Contains(u.Id))
            .ToDictionaryAsync(u=>u.Id,u=>u.EstActif);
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

    private IActionResult Alerte(string cle)
    {
        TempData["CompteInfo"] = t[cle].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Compte(int id)
    {
        var fiche = await _context.Etudiants.AsNoTracking().SingleOrDefaultAsync(e=>e.EtudiantId==id);
        if (fiche == null) return NotFound();
        if (fiche.UserId != null) return Alerte("Linked");
        return View(fiche);
    }

    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> Compte(int id, string? emailAffiche, [FromForm] string? secret, [FromForm] string? confirmation)
        => Enregistrer(id,null,"Compte",secret,confirmation,emailAffiche);

    [HttpPost,ValidateAntiForgeryToken]
    public Task<IActionResult> Create([Bind("Nom,Prenom,Email,DateNaissance,Telephone,FiliereId")] Etudiant element,
        [FromForm] string? secret,[FromForm] string? confirmation)
        => Enregistrer(0,element,"Create",secret,confirmation);

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id,[Bind("EtudiantId,Nom,Prenom,Email,DateNaissance,Telephone,FiliereId")] Etudiant element)
    {
        if (id<=0 || id!=element.EtudiantId) return BadRequest();
        return await Enregistrer(id,element,"Edit");
    }

    private async Task<ApplicationUser?> CompteEtudiant(string uid)
    {
        var u = await users.FindByIdAsync(uid);
        if (u == null) return null;
        var roles = await users.GetRolesAsync(u);
        return roles.Count==1 && roles.Contains("Etudiant") ? u : null;
    }

    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Etat(int id,bool? activer)
    {
        if (activer == null) return BadRequest();
        var uid = await _context.Etudiants.Where(e=>e.EtudiantId==id).Select(e=>e.UserId).SingleOrDefaultAsync();
        if (uid == null) return NotFound();
        var u = await CompteEtudiant(uid);
        if (u == null) return Forbid();
        u.EstActif = activer.Value;
        var resultat = await users.UpdateSecurityStampAsync(u);
        return Alerte(resultat.Succeeded ? "Saved" : "Error");
    }

    private async Task<IActionResult> Enregistrer(int id, Etudiant? saisie, string vue,
        string? secret=null,string? confirmation=null,string? emailAffiche=null)
    {
        bool creer = vue=="Create", compteSeul = vue=="Compte";
        if (saisie != null)
        {
            ModelState.Remove("Filiere");
            if (!await _context.Filieres.AnyAsync(f=>f.FiliereId==saisie.FiliereId))
                ModelState.AddModelError("FiliereId",_localizer["SelectProgram"].Value);
            if (!ModelState.IsValid) return await Formulaire(saisie,vue);
        }
        try
        {
            // La même transaction couvre Identity, Etudiant et InscriptionModule.
            await using var tx = await identite.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var options = new DbContextOptionsBuilder<ScolariteContext>()
                .UseSqlServer(identite.Database.GetDbConnection()).Options;
            await using var db = new ScolariteContext(options);
            await db.Database.UseTransactionAsync(tx.GetDbTransaction());
            var fiche = creer ? new Etudiant() : await db.Etudiants.FindAsync(id);
            if (fiche == null) return NotFound();
            if (compteSeul && (fiche.UserId != null || fiche.Email != emailAffiche)) return Alerte("Conflict");
            bool affecter = creer || (saisie != null && saisie.FiliereId!=fiche.FiliereId);
            if (saisie != null)
            {
                fiche.Nom=saisie.Nom.Trim();
                fiche.Prenom=saisie.Prenom.Trim();
                fiche.Email=saisie.Email.Trim();
                fiche.DateNaissance=saisie.DateNaissance;
                fiche.Telephone=saisie.Telephone?.Trim();
                fiche.FiliereId=saisie.FiliereId;
            }
            async Task<IActionResult> Erreur(string cle)
            {
                ModelState.AddModelError("",t[cle].Value);
                if (compteSeul) return View(vue,fiche);
                return await Formulaire(saisie!,vue);
            }
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(fiche.Email)
                || string.IsNullOrWhiteSpace(fiche.Email)) return await Erreur("Invalid");
            if (await db.Etudiants.AnyAsync(e=>e.Email==fiche.Email && e.EtudiantId!=id))
                return await Erreur("Duplicate");
            if (creer || compteSeul || fiche.UserId != null)
            {
                bool nouveau = fiche.UserId == null;
                var u = nouveau ? new ApplicationUser { EstActif=true } : await CompteEtudiant(fiche.UserId!);
                if (u == null) return Forbid();
                if (nouveau && (string.IsNullOrWhiteSpace(secret) || secret.Length>128 || secret!=confirmation))
                    return await Erreur("Mismatch");
                if (u.Email!=fiche.Email) u.EmailConfirmed=false;
                if (u.PhoneNumber!=fiche.Telephone) u.PhoneNumberConfirmed=false;
                u.Email=u.UserName=fiche.Email;
                u.Nom=fiche.Nom;
                u.Prenom=fiche.Prenom;
                u.PhoneNumber=fiche.Telephone;
                var result = nouveau ? await users.CreateAsync(u,secret!) : await users.UpdateSecurityStampAsync(u);
                if (!result.Succeeded)
                {
                    var codes=result.Errors.Select(x=>x.Code).ToList();
                    return await Erreur(codes.Any(x=>x.StartsWith("Duplicate")) ? "Duplicate" :
                        codes.Any(x=>x.StartsWith("Password")) ? "Rules" : "Error");
                }
                if (nouveau && !(await users.AddToRoleAsync(u,"Etudiant")).Succeeded)
                    return await Erreur("Error");
                fiche.UserId=u.Id;
            }
            if (creer) db.Etudiants.Add(fiche);
            await db.SaveChangesAsync();
            if (affecter) await InscriptionService.CompleterAsync(db,etudiant:fiche.EtudiantId);
            await tx.CommitAsync();
            return Alerte("Saved");
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException or InvalidOperationException)
        {
            HttpContext.RequestServices.GetRequiredService<ILogger<EtudiantsController>>()
                .LogError(ex,"Enregistrement étudiant {Id}",id);
            return Alerte("Error");
        }
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        if (id == null) return NotFound();
        var element = await _context.Etudiants.FindAsync(id.Value);
        if (element == null) return NotFound();
        if (element.UserId != null) return Alerte("Linked");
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
