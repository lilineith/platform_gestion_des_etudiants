using System.Reflection;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Module = GestionScolarite.Models.Module;

namespace GestionScolarite.Data;

public static class TestDataSeeder
{
    public static string LastStatus { get; set; } = "";

    public static async Task<(bool Created, string Message)> SeedAsync(
        ScolariteContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        bool force = false)
    {
        string phase = "Initialisation";
        var warnings = new List<string>();

        try
        {
            foreach (var role in new[] { "Admin", "Enseignant", "Etudiant" })
            {
                if (!await roleManager.RoleExistsAsync(role))
                    await roleManager.CreateAsync(new IdentityRole(role));
            }

            bool hasData = await db.Etudiants.AnyAsync()
                        || await db.Enseignants.AnyAsync()
                        || await db.Filieres.AnyAsync()
                        || await db.InscriptionModules.AnyAsync();

            if (hasData && !force)
            {
                var msg = "Des données existent déjà.";
                LastStatus = "OK - " + msg;
                return (false, msg);
            }

            if (force)
            {
                phase = "Nettoyage des tables";
                db.ChangeTracker.Clear();

                string[] sqls =
                {
                    "DELETE FROM SuiviPresence",
                    "DELETE FROM SuiviEvaluation",
                    "DELETE FROM InscriptionModule",
                    "DELETE FROM EnseignantModule",
                    "DELETE FROM ModuleTraduction",
                    "DELETE FROM FiliereTraduction",
                    "DELETE FROM Module",
                    "DELETE FROM Etudiant",
                    "DELETE FROM Enseignant",
                    "DELETE FROM Filiere"
                };

                foreach (var sql in sqls)
                {
                    try { await db.Database.ExecuteSqlRawAsync(sql); }
                    catch { /* table déjà vide ou absente */ }
                }
            }

            var annee = InscriptionService.Annee;
            var anneePrec = "2025-2026";

            static void FillStrings(object entity, string baseName)
            {
                foreach (var p in entity.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (!p.CanWrite) continue;
                    if (p.PropertyType != typeof(string)) continue;
                    if (p.GetValue(entity) is string s && !string.IsNullOrWhiteSpace(s)) continue;
                    if (p.Name.Contains("Email", StringComparison.OrdinalIgnoreCase)) continue;

                    var val = p.Name.Contains("Code", StringComparison.OrdinalIgnoreCase)
                        ? baseName.ToUpperInvariant()
                        : p.Name.Contains("Desc", StringComparison.OrdinalIgnoreCase)
                            ? $"Description {baseName}"
                            : baseName;

                    p.SetValue(entity, val);
                }
            }

            // 1. Filières
            phase = "Filières";
            var fGI = new Filiere { Nom = "Génie Informatique" }; FillStrings(fGI, "GI");
            var fGC = new Filiere { Nom = "Génie Civil" }; FillStrings(fGC, "GC");
            var fGE = new Filiere { Nom = "Génie Électrique & Systèmes Embarqués" }; FillStrings(fGE, "GE");
            var fGIM = new Filiere { Nom = "Génie Industriel & Management" }; FillStrings(fGIM, "GIM");
            db.Filieres.AddRange(fGI, fGC, fGE, fGIM);
            await db.SaveChangesAsync();

            // 2. Modules
            phase = "Modules";
            Module M(string intitule, decimal coef, int fid, string code)
            {
                var m = new Module { Intitule = intitule, Coefficient = coef, FiliereId = fid };
                FillStrings(m, code);
                return m;
            }

            var mAlgo = M("Algorithmique & Structures de Données", 3, fGI.FiliereId, "ALGO");
            var mBdd = M("Bases de Données Avancées", 2, fGI.FiliereId, "BDD");
            var mWeb = M("Développement Web & .NET", 3, fGI.FiliereId, "WEB");
            var mRes = M("Réseaux & Sécurité Informatique", 2, fGI.FiliereId, "RES");
            var mRdm = M("Résistance des Matériaux", 4, fGC.FiliereId, "RDM");
            var mBeton = M("Béton Armé & Fondations", 3, fGC.FiliereId, "BETON");
            var mTopo = M("Topographie & Géotechnique", 2, fGC.FiliereId, "TOPO");
            var mElec = M("Électronique Analogique & Numérique", 3, fGE.FiliereId, "ELEC");
            var mAuto = M("Automatique & Systèmes Embarqués", 3, fGE.FiliereId, "AUTO");
            var mProd = M("Gestion de Production & Supply Chain", 2, fGIM.FiliereId, "PROD");
            var mCompta = M("Comptabilité Analytique & Finance", 2, fGIM.FiliereId, "COMPTA");

            db.Modules.AddRange(mAlgo, mBdd, mWeb, mRes, mRdm, mBeton, mTopo, mElec, mAuto, mProd, mCompta);
            await db.SaveChangesAsync();

            var modulesParFiliere = new Dictionary<int, List<Module>>
            {
                [fGI.FiliereId] = new() { mAlgo, mBdd, mWeb, mRes },
                [fGC.FiliereId] = new() { mRdm, mBeton, mTopo },
                [fGE.FiliereId] = new() { mElec, mAuto },
                [fGIM.FiliereId] = new() { mProd, mCompta }
            };

            async Task<ApplicationUser> CreerOuRecupererAsync(string email, string pwd, string prenom, string nom, string tel, string role)
            {
                var existant = await userManager.FindByEmailAsync(email);
                if (existant != null)
                {
                    if (!await userManager.IsInRoleAsync(existant, role))
                        await userManager.AddToRoleAsync(existant, role);
                    return existant;
                }

                var u = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    Prenom = prenom,
                    Nom = nom,
                    PhoneNumber = tel,
                    EstActif = true,
                    DateCreation = DateTime.UtcNow
                };
                var res = await userManager.CreateAsync(u, pwd);
                if (!res.Succeeded)
                    throw new InvalidOperationException($"User {email} : " + string.Join("; ", res.Errors.Select(e => e.Description)));
                await userManager.AddToRoleAsync(u, role);
                return u;
            }

            // 3. Étudiants
            phase = "Étudiants";
            var eleves = new (string Email, string Pwd, string Prenom, string Nom, string Tel, DateOnly Naiss, Filiere Filiere)[]
            {
                ("etudiant@test.com", "Etudiant@Pass123", "Yassine", "El Idrissi", "0661000001", new DateOnly(2003, 4, 12), fGI),
                ("salma.bennis@emsi.ma", "Etudiant@Pass123", "Salma", "Bennis", "0661000002", new DateOnly(2003, 9, 25), fGI),
                ("mehdi.ouazzani@emsi.ma", "Etudiant@Pass123", "Mehdi", "Ouazzani", "0661000003", new DateOnly(2002, 11, 3), fGI),
                ("lina.berrada@emsi.ma", "Etudiant@Pass123", "Lina", "Berrada", "0661000004", new DateOnly(2004, 2, 18), fGI),
                ("anas.kettani@emsi.ma", "Etudiant@Pass123", "Anas", "Kettani", "0661000005", new DateOnly(2002, 7, 30), fGC),
                ("imane.fassi@emsi.ma", "Etudiant@Pass123", "Imane", "Fassi", "0661000006", new DateOnly(2003, 1, 14), fGC),
                ("hamza.mansouri@emsi.ma", "Etudiant@Pass123", "Hamza", "Mansouri", "0661000007", new DateOnly(2003, 6, 22), fGE),
                ("sara.belkadi@emsi.ma", "Etudiant@Pass123", "Sara", "Belkadi", "0661000008", new DateOnly(2004, 8, 5), fGE),
                ("reda.naciri@emsi.ma", "Etudiant@Pass123", "Reda", "Naciri", "0661000009", new DateOnly(2002, 12, 9), fGIM),
                ("kenza.lahlou@emsi.ma", "Etudiant@Pass123", "Kenza", "Lahlou", "0661000010", new DateOnly(2003, 3, 28), fGIM)
            };

            var fiches = new List<Etudiant>();
            foreach (var el in eleves)
            {
                var u = await CreerOuRecupererAsync(el.Email, el.Pwd, el.Prenom, el.Nom, el.Tel, "Etudiant");
                var fiche = new Etudiant
                {
                    Nom = el.Nom,
                    Prenom = el.Prenom,
                    Email = el.Email,
                    Telephone = el.Tel,
                    DateNaissance = el.Naiss,
                    FiliereId = el.Filiere.FiliereId,
                    UserId = u.Id
                };
                FillStrings(fiche, el.Nom);
                db.Etudiants.Add(fiche);
                fiches.Add(fiche);
            }
            await db.SaveChangesAsync();

            // 4. Inscriptions
            phase = "Inscriptions";
            var inscriptions = new List<InscriptionModule>();
            foreach (var fiche in fiches)
            {
                foreach (var mod in modulesParFiliere[fiche.FiliereId])
                {
                    var ins = new InscriptionModule
                    {
                        EtudiantId = fiche.EtudiantId,
                        ModuleId = mod.ModuleId,
                        AnneeUniversitaire = annee,
                        Note = null,
                        Statut = "Inscrit"
                    };
                    FillStrings(ins, "Inscription");
                    inscriptions.Add(ins);
                }
            }
            db.InscriptionModules.AddRange(inscriptions);
            await db.SaveChangesAsync();

            InscriptionModule Ins(int idx, Module mod) =>
                inscriptions.First(i => i.EtudiantId == fiches[idx].EtudiantId && i.ModuleId == mod.ModuleId);

            // 5. Notes
            phase = "Notes";
            void Noter(InscriptionModule ins, decimal controle, decimal examen, decimal? rattrapage = null)
            {
                var finale = ResultatsScolaires.CalculerNoteFinale(controle, examen, rattrapage);
                ins.Note = finale;
                ins.Statut = finale >= 10 ? "Validé" : (rattrapage.HasValue ? "Non validé" : "Rattrapage");
                db.EvaluationsSuivi.Add(new SuiviEvaluation
                {
                    InscriptionId = ins.InscriptionId,
                    Controle = controle,
                    Examen = examen,
                    Rattrapage = rattrapage
                });
            }

            // Yassine : 11.20 (coef 3), 19.40 (coef 2) => moyenne 14.48 (2/4), mWeb & mRes sans note
            Noter(Ins(0, mAlgo), 10, 8, 12); // 11.20
            Noter(Ins(0, mBdd), 20, 19);     // 19.40

            Noter(Ins(1, mAlgo), 8, 11, 11);
            Noter(Ins(1, mBdd), 12, 13);
            Noter(Ins(1, mWeb), 15, 16);
            Noter(Ins(1, mRes), 9, 10);

            Noter(Ins(2, mAlgo), 6, 8);
            Noter(Ins(2, mBdd), 11, 10);
            Noter(Ins(2, mWeb), 13, 12);

            Noter(Ins(3, mAlgo), 16, 17);
            Noter(Ins(3, mBdd), 14, 15);
            Noter(Ins(3, mWeb), 18, 19);
            Noter(Ins(3, mRes), 12, 11);

            Noter(Ins(4, mRdm), 9, 8, 14);
            Noter(Ins(4, mBeton), 11, 12);

            Noter(Ins(5, mRdm), 10, 10);
            Noter(Ins(5, mBeton), 13, 14);
            Noter(Ins(5, mTopo), 8, 9);

            Noter(Ins(6, mElec), 12, 14);
            Noter(Ins(6, mAuto), 15, 13);

            Noter(Ins(7, mElec), 9, 11);

            Noter(Ins(8, mProd), 14, 15);
            Noter(Ins(8, mCompta), 10, 11);

            Noter(Ins(9, mProd), 12, 12);

            await db.SaveChangesAsync();

            // 6. Année précédente
            phase = "Inscriptions N-1";
            var insPrev = new List<InscriptionModule>();
            foreach (var idx in new[] { 0, 1, 4, 6 })
            {
                var fiche = fiches[idx];
                foreach (var mod in modulesParFiliere[fiche.FiliereId].Take(2))
                {
                    insPrev.Add(new InscriptionModule
                    {
                        EtudiantId = fiche.EtudiantId,
                        ModuleId = mod.ModuleId,
                        AnneeUniversitaire = anneePrec,
                        Note = 13.50m,
                        Statut = "Validé"
                    });
                }
            }
            db.InscriptionModules.AddRange(insPrev);
            await db.SaveChangesAsync();

            foreach (var ip in insPrev)
            {
                db.EvaluationsSuivi.Add(new SuiviEvaluation
                {
                    InscriptionId = ip.InscriptionId,
                    Controle = 13m,
                    Examen = 13.5m
                });
            }
            await db.SaveChangesAsync();

            // 7. Présences / Absences
            phase = "Présences";
            var presences = new List<SuiviPresence>();
            var baseDate = new DateTime(2026, 11, 9, 8, 30, 0);

            void AjouterSeances(InscriptionModule ins, params (int offsetDays, string etat)[] seances)
            {
                foreach (var (d, etat) in seances)
                {
                    presences.Add(new SuiviPresence
                    {
                        InscriptionId = ins.InscriptionId,
                        Seance = baseDate.AddDays(d),
                        Etat = etat
                    });
                }
            }

            AjouterSeances(Ins(0, mAlgo), (0, "P"), (2, "A"), (7, "P"), (9, "J"), (14, "P"));
            AjouterSeances(Ins(0, mBdd), (1, "P"), (8, "A"), (15, "P"));
            AjouterSeances(Ins(0, mWeb), (2, "P"), (9, "P"), (16, "P"));
            AjouterSeances(Ins(0, mRes), (3, "J"), (10, "P"));

            for (int i = 1; i < fiches.Count; i++)
            {
                foreach (var ins in inscriptions.Where(x => x.EtudiantId == fiches[i].EtudiantId))
                {
                    AjouterSeances(ins, (0, "P"), (7, i % 3 == 0 ? "A" : "P"), (14, i % 4 == 0 ? "J" : "P"));
                }
            }
            db.PresencesSuivi.AddRange(presences);
            await db.SaveChangesAsync();

            // 8. Enseignants
            phase = "Enseignants";
            var uProf1 = await CreerOuRecupererAsync("prof@test.com", "Prof@Pass123", "Karim", "Benjelloun", "0661123401", "Enseignant");
            var uProf2 = await CreerOuRecupererAsync("salma.elamrani@emsi.ma", "Prof@Pass123", "Salma", "El Amrani", "0661123402", "Enseignant");
            var uProf3 = await CreerOuRecupererAsync("youssef.tazi@emsi.ma", "Prof@Pass123", "Youssef", "Tazi", "0661123403", "Enseignant");
            var uProf4 = await CreerOuRecupererAsync("nadia.chraibi@emsi.ma", "Prof@Pass123", "Nadia", "Chraibi", "0661123404", "Enseignant");
            var uProf5 = await CreerOuRecupererAsync("omar.alaoui@emsi.ma", "Prof@Pass123", "Omar", "Alaoui", "0661123405", "Enseignant");

            var e1 = new Enseignant { Specialite = "Génie Informatique & Systèmes d'Information", UserId = uProf1.Id };
            var e2 = new Enseignant { Specialite = "Génie Civil & Structures", UserId = uProf2.Id };
            var e3 = new Enseignant { Specialite = "Électronique & Systèmes Embarqués", UserId = uProf3.Id };
            var e4 = new Enseignant { Specialite = "Management Industriel & Finance", UserId = uProf4.Id };
            var e5 = new Enseignant { Specialite = "Réseaux, BDD & Cybersécurité", UserId = uProf5.Id };
            db.Enseignants.AddRange(e1, e2, e3, e4, e5);
            await db.SaveChangesAsync();

            // 9. Affectations
            phase = "Affectations";
            try
            {
                void Affecter(Enseignant ens, Module mod, string an)
                {
                    var em = new EnseignantModule();
                    foreach (var p in typeof(EnseignantModule).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (!p.CanWrite) continue;

                        if (p.Name.Equals("EnseignantId", StringComparison.OrdinalIgnoreCase))
                        { p.SetValue(em, ens.EnseignantId); continue; }
                        if (p.Name.Equals("ModuleId", StringComparison.OrdinalIgnoreCase))
                        { p.SetValue(em, mod.ModuleId); continue; }

                        if (p.PropertyType == typeof(string) && p.Name != "Enseignant" && p.Name != "Module")
                        {
                            if (p.GetValue(em) is string s && !string.IsNullOrWhiteSpace(s)) continue;
                            p.SetValue(em, an);
                        }
                        else if (p.PropertyType == typeof(int) && p.Name.Contains("Annee", StringComparison.OrdinalIgnoreCase))
                        {
                            var digits = new string(an.Where(char.IsDigit).ToArray());
                            p.SetValue(em, digits.Length >= 4 ? int.Parse(digits[..4]) : 2026);
                        }
                    }
                    db.Set<EnseignantModule>().Add(em);
                }

                // prof@test.com : mAlgo, mBdd, mWeb (GI)
                Affecter(e1, mAlgo, annee);
                Affecter(e1, mBdd, annee);
                Affecter(e1, mWeb, annee);

                Affecter(e5, mRes, annee);
                Affecter(e2, mRdm, annee);
                Affecter(e2, mBeton, annee);
                Affecter(e2, mTopo, annee);
                Affecter(e3, mElec, annee);
                Affecter(e3, mAuto, annee);
                Affecter(e4, mProd, annee);
                Affecter(e4, mCompta, annee);

                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                db.ChangeTracker.Clear();
                warnings.Add("Affectations : " + (ex.InnerException?.Message ?? ex.Message));
            }

            var resultMsg = $"OK : 4 filières, 11 modules, {fiches.Count} étudiants, 5 enseignants, {inscriptions.Count} inscriptions, notes et absences.";
            if (warnings.Count > 0) resultMsg += " | " + string.Join(" ; ", warnings);

            LastStatus = resultMsg;
            return (true, resultMsg);
        }
        catch (Exception ex)
        {
            var err = $"ERR étape « {phase} » : {ex.InnerException?.Message ?? ex.Message}";
            LastStatus = err;
            return (false, err);
        }
    }
}