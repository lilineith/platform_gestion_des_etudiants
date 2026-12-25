using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Data;

// Extension du contexte existant.
public partial class ScolariteContext
{
    // Gestion des évaluations.
    public DbSet<SuiviEvaluation> EvaluationsSuivi
        => Set<SuiviEvaluation>();

    // Gestion des présences et absences.
    public DbSet<SuiviPresence> PresencesSuivi
        => Set<SuiviPresence>();
}

// Modèle des évaluations.
[Table("SuiviEvaluation", Schema = "dbo")]
public class SuiviEvaluation
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int InscriptionId { get; set; }

    [Precision(4, 2)]
    [Range(0, 20)]
    public decimal? Controle { get; set; }

    [Precision(4, 2)]
    [Range(0, 20)]
    public decimal? Examen { get; set; }

    [Precision(4, 2)]
    [Range(0, 20)]
    public decimal? Rattrapage { get; set; }
}

// Modèle des présences et absences.
[Table("SuiviPresence", Schema = "dbo")]
[PrimaryKey(nameof(InscriptionId), nameof(Seance))]
public class SuiviPresence
{
    public int InscriptionId { get; set; }

    [Precision(0)]
    public DateTime Seance { get; set; }

    // P = Présent
    // A = Absence non justifiée
    // J = Absence justifiée
    [Unicode(false)]
    [MaxLength(1)]
    [RegularExpression("^[PAJ]$")]
    public string Etat { get; set; } = null!;
}