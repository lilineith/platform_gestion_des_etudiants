using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Models;

[PrimaryKey("FiliereId", "Langue")]
[Table("FiliereTraduction")]
public partial class FiliereTraduction
{
    [Key]
    public int FiliereId { get; set; }

    [Key]
    [StringLength(10)]
    public string Langue { get; set; } = null!;

    [StringLength(100)]
    public string Nom { get; set; } = null!;

    [ForeignKey("FiliereId")]
    [InverseProperty("FiliereTraductions")]
    public virtual Filiere Filiere { get; set; } = null!;
}
