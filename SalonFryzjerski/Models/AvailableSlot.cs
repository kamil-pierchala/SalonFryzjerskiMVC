namespace SalonFryzjerski.Models;

public class AvailableSlot
{
	public int Id { get; set; }
	public int ServiceId { get; set; }
	public Service Service { get; set; } = null!;
	public DateTime Date { get; set; }
	public bool IsBooked { get; set; }
}
