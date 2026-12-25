using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Models;

[Table("Module")]
public partial class Module
{
    [Key]
    public int ModuleId { get; set; }

    [StringLength(100)]
    public string Intitule { get; set; } = null!;

    [Column(TypeName = "decimal(5, 2)")]
    public decimal Coefficient { get; set; }

    public int FiliereId { get; set; }

    [ForeignKey("FiliereId")]
    [InverseProperty("Modules")]
    public virtual Filiere Filiere { get; set; } = null!;

    [InverseProperty("Module")]
    public virtual ICollection<ModuleTraduction> ModuleTraductions { get; set; } = new List<ModuleTraduction>();

    // AJOUTÉ : inscriptions des étudiants à ce module.
    [InverseProperty("Module")]
    public virtual ICollection<InscriptionModule>
        InscriptionModules
    { get; set; }
        = new List<InscriptionModule>();
}
