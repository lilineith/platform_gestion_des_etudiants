using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Models;

[Table("InscriptionModule")]
[Index("EtudiantId", "ModuleId", "AnneeUniversitaire",
    Name = "UQ_Inscription", IsUnique = true)]
public partial class InscriptionModule
{
    [Key]
    public int InscriptionId { get; set; }

    public int EtudiantId { get; set; }

    public int ModuleId { get; set; }

    [StringLength(9)]
    [Unicode(false)]
    public string AnneeUniversitaire { get; set; } = null!;

    public DateOnly DateInscription { get; set; }

    [Column(TypeName = "decimal(4, 2)")]
    [Range(0, 20)]
    public decimal? Note { get; set; }

    [StringLength(30)]
    public string Statut { get; set; } = "Inscrit";

    // Relation avec l'étudiant.
    [ForeignKey("EtudiantId")]
    [InverseProperty("InscriptionModules")]
    public virtual Etudiant Etudiant { get; set; } = null!;

    // Relation avec le module.
    [ForeignKey("ModuleId")]
    [InverseProperty("InscriptionModules")]
    public virtual Module Module { get; set; } = null!;
}