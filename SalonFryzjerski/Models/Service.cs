using System.ComponentModel.DataAnnotations;

namespace SalonFryzjerski.Models;

public class Service
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string Description { get; set; } = string.Empty;

    [Range(0.01, 10000)]
    public decimal Price { get; set; }

    public List<Reservation> Reservations { get; set; } = new();
    public List<AvailableSlot> AvailableSlots { get; set; } = new();
}
