using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Models;

[Table("Filiere")]
[Index("Code", Name = "UQ__Filiere__A25C5AA76A8F896A", IsUnique = true)]
public partial class Filiere
{
    [Key]
    public int FiliereId { get; set; }

    [StringLength(100)]
    public string Nom { get; set; } = null!;

    [StringLength(10)]
    public string Code { get; set; } = null!;

    [InverseProperty("Filiere")]
    public virtual ICollection<Etudiant> Etudiants { get; set; } = new List<Etudiant>();

    [InverseProperty("Filiere")]
    public virtual ICollection<FiliereTraduction> FiliereTraductions { get; set; } = new List<FiliereTraduction>();

    [InverseProperty("Filiere")]
    public virtual ICollection<Module> Modules { get; set; } = new List<Module>();
}
