using System.Globalization;
using System.Text.RegularExpressions;
using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace GestionScolarite.Controllers;

public class NotesController(ScolariteContext contexte, TranslationService service,
    IStringLocalizer<SaisieGroupe> messages) : GroupeController(contexte,service,messages)
{
    private async Task<SaisieGroupe> PageNotes(int filiereId,int moduleId,string? annee)
    {
        var g = await Charger(filiereId,moduleId,annee);
        var ids = g.Lignes.Select(i => i.InscriptionId).ToList();
        if (ids.Count > 0)
            g.Notes = await contexte.EvaluationsSuivi.Where(n => ids.Contains(n.InscriptionId))
                .ToDictionaryAsync(n => n.InscriptionId);

        // Moyenne individuelle de la filière pour cette année uniquement.
        var etudiants = g.Lignes.Select(i => i.EtudiantId).ToList();
        if (User.IsInRole("Admin") && etudiants.Count > 0)
        {
            var resultats = await contexte.InscriptionModules.AsNoTracking()
                .Where(i => etudiants.Contains(i.EtudiantId) && i.AnneeUniversitaire == g.Annee
                    && i.Module.FiliereId == filiereId)
                .Select(i => new { i.EtudiantId, i.Note, i.Module.Coefficient }).ToListAsync();

            foreach (var groupe in resultats.GroupBy(i => i.EtudiantId))
            {
                var moyenne = ResultatsScolaires.CalculerMoyenne(
                    groupe.Select(i => (i.Note, (decimal)i.Coefficient)));

                var texte = moyenne.CoefficientInvalide
                    ? messages["BadWeight"].Value
                    : (moyenne.Moyenne.HasValue ? moyenne.Moyenne.Value.ToString("0.00") : "—");

                g.Moyennes[groupe.Key] = $"{texte} ({moyenne.ModulesNotes}/{moyenne.ModulesTotal})";
            }
        }
        return g;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int filiereId=0,int moduleId=0,string? annee=null)
        => View(await PageNotes(filiereId,moduleId,annee));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Enregistrer(int filiereId,int moduleId,string annee)
    {
        var g = await PageNotes(filiereId,moduleId,annee);
        if (g.Lignes.Count == 0 || g.Annee != annee) return BadRequest();
        var form = await Request.ReadFormAsync();
        foreach (var i in g.Lignes)
        {
            int id = i.InscriptionId;
            // Un champ absent ne doit jamais effacer une note.
            if (!form.ContainsKey($"c{id}")) continue;

            decimal? Lire(string cle)
            {
                string brut = form[cle].ToString().Trim().Replace(',', '.').Replace('٫','.');
                if (form.ContainsKey(cle) && brut.Length == 0) return null;
                if (Regex.IsMatch(brut, @"^[0-9]{1,2}(\.[0-9]{1,2})?\z") &&
                    decimal.TryParse(brut,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n)
                    && n <= 20) return n;
                ModelState.AddModelError(cle, $"{i.Etudiant.Nom} {i.Etudiant.Prenom} — {messages["GradeError"].Value}");
                return null;
            }

            var controle = Lire($"c{id}");
            var examen = Lire($"e{id}");
            var rattrapage = Lire($"r{id}");
            var n = g.Notes.GetValueOrDefault(id);
            if (!ModelState.IsValid) continue;

            // Préserver les anciens résultats manuels tant que la ligne n'est pas modifiée.
            if (controle == n?.Controle && examen == n?.Examen && rattrapage == n?.Rattrapage
                && !form.ContainsKey($"calcul{id}")) continue;

            decimal? finale = null;
            string statut = "Inscrit";
            if (controle.HasValue && examen.HasValue)
            {
                finale = ResultatsScolaires.CalculerNoteFinale(controle.Value, examen.Value);
                if (finale >= 10 && rattrapage.HasValue)
                {
                    ModelState.AddModelError("", $"{i.Etudiant.Nom} — {messages["ResitError"].Value}");
                    continue;
                }
                if (rattrapage.HasValue)
                    finale = ResultatsScolaires.CalculerNoteFinale(controle.Value, examen.Value, rattrapage);
                statut = finale >= 10 ? "Validé" : rattrapage.HasValue ? "Non validé" : "Rattrapage";
            }
            else if (rattrapage.HasValue || i.Note.HasValue)
            {
                ModelState.AddModelError("", $"{i.Etudiant.Nom} — {messages["Incomplete"].Value}");
                continue;
            }

            if (n == null && (controle != null || examen != null || rattrapage != null))
            {
                n = new SuiviEvaluation { InscriptionId = id };
                contexte.EvaluationsSuivi.Add(n);
            }
            if (n != null)
            {
                n.Controle = controle;
                n.Examen = examen;
                n.Rattrapage = rattrapage;
            }

            // Les champs calculés ne sont jamais lus dans le formulaire.
            i.Note = finale;
            i.Statut = statut;
        }
        return await Sauver(g);
    }
}