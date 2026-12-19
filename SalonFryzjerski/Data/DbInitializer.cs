using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SalonFryzjerski.Models;

namespace SalonFryzjerski.Data;

public static class DbInitializer
{
	public static async Task SeedAsync(IServiceProvider services)
	{
		using var scope = services.CreateScope();
		var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
		var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
		var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

		await context.Database.MigrateAsync();

		foreach (var role in new[] { "Admin", "User" })
		{
			if (!await roleManager.RoleExistsAsync(role))
				await roleManager.CreateAsync(new IdentityRole(role));
		}

		const string adminEmail = "admin@salon.local";
		if (await userManager.FindByEmailAsync(adminEmail) is null)
		{
			var admin = new AppUser
			{
				UserName = adminEmail,
				Email = adminEmail,
				EmailConfirmed = true,
				FullName = "Administrator Salonu"
			};
			await userManager.CreateAsync(admin, "Admin123!");
			await userManager.AddToRoleAsync(admin, "Admin");
		}

		const string userEmail = "user@salon.local";
		if (await userManager.FindByEmailAsync(userEmail) is null)
		{
			var user = new AppUser
			{
				UserName = userEmail,
				Email = userEmail,
				EmailConfirmed = true,
				FullName = "Jan Kowalski"
			};
			await userManager.CreateAsync(user, "User123!");
			await userManager.AddToRoleAsync(user, "User");
		}

		if (!await context.Services.AnyAsync())
		{
			var haircut = new Service { Name = "Strzy¿enie mêskie", Description = "Konsultacja, mycie, strzy¿enie i stylizacja.", Price = 70m };
			var beard = new Service { Name = "Trymowanie brody", Description = "Konturowanie brzytw¹, olejek i gor¹cy rêcznik.", Price = 55m };
			var combo = new Service { Name = "Combo: w³osy + broda", Description = "Pe³ny pakiet fryzjersko-barberski.", Price = 115m };

			context.Services.AddRange(haircut, beard, combo);
			await context.SaveChangesAsync();

			var baseDay = DateTime.Today.AddDays(1);
			var slots = new List<AvailableSlot>();
			foreach (var service in new[] { haircut, beard, combo })
			{
				for (int hour = 10; hour <= 15; hour += 2)
				{
					slots.Add(new AvailableSlot
					{
						ServiceId = service.Id,
						Date = baseDay.AddHours(hour),
						IsBooked = false
					});
				}
			}
			context.AvailableSlots.AddRange(slots);
			await context.SaveChangesAsync();
		}
	}
}
