using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Models;

[PrimaryKey("ModuleId", "Langue")]
[Table("ModuleTraduction")]
public partial class ModuleTraduction
{
    [Key]
    public int ModuleId { get; set; }

    [Key]
    [StringLength(10)]
    public string Langue { get; set; } = null!;

    [StringLength(100)]
    public string Intitule { get; set; } = null!;

    [ForeignKey("ModuleId")]
    [InverseProperty("ModuleTraductions")]
    public virtual Module Module { get; set; } = null!;
}
