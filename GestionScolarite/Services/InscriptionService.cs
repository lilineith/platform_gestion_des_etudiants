using GestionScolarite.Data;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Services;

// AJOUTÉ : règle commune aux trois contrôleurs, sans changement de Program.cs.
public static class InscriptionService
{
    // À adapter à chaque rentrée selon le calendrier de l'établissement.
    public const string Annee = "2026-2027";

    // Les paramètres sont transmis à SQL Server par EF Core.
    // Aucun UPDATE ni DELETE : les notes et les anciennes inscriptions restent intactes.
    public static Task<int> CompleterAsync(ScolariteContext db, int? etudiant = null, int? module = null)
    {
        int e = etudiant ?? 0, m = module ?? 0;
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [InscriptionModule]
              ([EtudiantId],[ModuleId],[AnneeUniversitaire],[DateInscription],[Statut])
            SELECT e.EtudiantId, m.ModuleId, {Annee}, CONVERT(date, GETDATE()), N'Inscrit'
            FROM [Etudiant] e
            JOIN [Module] m ON m.FiliereId = e.FiliereId
            WHERE ({e} = 0 OR e.EtudiantId = {e})
              AND ({m} = 0 OR m.ModuleId = {m})
              AND NOT EXISTS (
                SELECT 1 FROM [InscriptionModule] i WITH (UPDLOCK,HOLDLOCK)
                WHERE i.EtudiantId = e.EtudiantId AND i.ModuleId = m.ModuleId
                  AND i.AnneeUniversitaire = {Annee}
              );
            """);
    }
}
