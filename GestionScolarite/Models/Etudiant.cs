using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Models;

[Table("Etudiant")]
[Index("Email", Name = "UQ__Etudiant__A9D10534F38CF5E2", IsUnique = true)]
public partial class Etudiant
{
    // Liaison facultative pour les fiches créées avant Identity.
    [StringLength(450), ConcurrencyCheck]
    public string? UserId { get; set; }

    [Key]
    public int EtudiantId { get; set; }

    [StringLength(50)]
    public string Nom { get; set; } = null!;

    [StringLength(50)]
    public string Prenom { get; set; } = null!;

    [StringLength(100)]
    public string Email { get; set; } = null!;

    public DateOnly? DateNaissance { get; set; }

    public int FiliereId { get; set; }

    [StringLength(20)]
    public string? Telephone { get; set; }

    [ForeignKey("FiliereId")]
    [InverseProperty("Etudiants")]
    public virtual Filiere Filiere { get; set; } = null!;

    // AJOUTÉ : inscriptions de l'étudiant aux modules.
    [InverseProperty("Etudiant")]
    public virtual ICollection<InscriptionModule>
        InscriptionModules
    { get; set; }
        = new List<InscriptionModule>();

}
