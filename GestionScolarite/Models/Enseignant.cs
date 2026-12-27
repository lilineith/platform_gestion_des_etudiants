using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Models;

[Table("Enseignant")]
[Index(nameof(UserId), IsUnique = true)]
public partial class Enseignant
{
    // Clé primaire.
    [Key]
    public int EnseignantId { get; set; }

    // Spécialité de l'enseignant.
    [Required]
    [StringLength(100)]
    public string Specialite { get; set; } = null!;

    // Identifiant du compte Identity.
    [Required]
    [StringLength(450)]
    public string UserId { get; set; } = null!;

    // Liste des affectations aux modules.
    public virtual ICollection<EnseignantModule>
        EnseignantModules
    { get; set; }
            = new List<EnseignantModule>();
}