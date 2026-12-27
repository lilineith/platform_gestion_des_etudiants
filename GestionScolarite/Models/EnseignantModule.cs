using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Models;

[Table("EnseignantModule")]

[PrimaryKey(
    nameof(EnseignantId),
    nameof(ModuleId),
    nameof(AnneeUniversitaire))]
public partial class EnseignantModule
{
    // Identifiant de l'enseignant.
    public int EnseignantId { get; set; }

    // Identifiant du module.
    public int ModuleId { get; set; }

    // Année universitaire.
    [Required]
    [StringLength(9)]
    [Unicode(false)]
    public string AnneeUniversitaire { get; set; } = null!;

    // Relation avec l'enseignant.
    [ForeignKey(nameof(EnseignantId))]
    [InverseProperty(nameof(Enseignant.EnseignantModules))]
    public virtual Enseignant Enseignant { get; set; } = null!;

    // Relation avec le module.
    [ForeignKey(nameof(ModuleId))]
    public virtual Module Module { get; set; } = null!;
}