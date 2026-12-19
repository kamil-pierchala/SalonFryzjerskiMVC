using System.ComponentModel.DataAnnotations;

namespace SalonFryzjerski.Models;

public class Reservation
{
    public int Id { get; set; }
    public DateTime Date { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;

    public int ServiceId { get; set; }
    public Service Service { get; set; } = null!;

    [Required, StringLength(20)]
    public string Status { get; set; } = "Pending";
}
