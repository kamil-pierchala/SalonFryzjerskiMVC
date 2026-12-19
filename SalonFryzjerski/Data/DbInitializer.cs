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
		}

		if (!await context.AvailableSlots.AnyAsync())
		{
			var allServices = await context.Services.ToListAsync();
			var haircut = allServices.First(s => s.Name.Contains("Strzy¿enie"));
			var beard = allServices.First(s => s.Name.Contains("Trymowanie"));
			var combo = allServices.First(s => s.Name.Contains("Combo"));

			var d1 = DateTime.Today.AddDays(1);
			var d2 = DateTime.Today.AddDays(2);
			var d3 = DateTime.Today.AddDays(3);
			var d4 = DateTime.Today.AddDays(4);
			var d7 = DateTime.Today.AddDays(7);

			var slots = new List<AvailableSlot>
			{
				new() { ServiceId = haircut.Id, Date = d1.AddHours(10).AddMinutes(30), IsBooked = false },
				new() { ServiceId = haircut.Id, Date = d1.AddHours(15), IsBooked = false },
				new() { ServiceId = haircut.Id, Date = d2.AddHours(11), IsBooked = false },
				new() { ServiceId = haircut.Id, Date = d2.AddHours(16).AddMinutes(30), IsBooked = false },
				new() { ServiceId = haircut.Id, Date = d4.AddHours(9).AddMinutes(30), IsBooked = false },
				new() { ServiceId = haircut.Id, Date = d7.AddHours(13), IsBooked = false },

				new() { ServiceId = beard.Id, Date = d1.AddHours(12), IsBooked = false },
				new() { ServiceId = beard.Id, Date = d2.AddHours(14), IsBooked = false },
				new() { ServiceId = beard.Id, Date = d3.AddHours(10), IsBooked = false },
				new() { ServiceId = beard.Id, Date = d3.AddHours(17), IsBooked = false },
				new() { ServiceId = beard.Id, Date = d7.AddHours(11).AddMinutes(30), IsBooked = false },

				new() { ServiceId = combo.Id, Date = d1.AddHours(13), IsBooked = false },
				new() { ServiceId = combo.Id, Date = d2.AddHours(9).AddMinutes(30), IsBooked = false },
				new() { ServiceId = combo.Id, Date = d3.AddHours(14).AddMinutes(30), IsBooked = false },
				new() { ServiceId = combo.Id, Date = d4.AddHours(16), IsBooked = false },
				new() { ServiceId = combo.Id, Date = d7.AddHours(15).AddMinutes(30), IsBooked = false }
			};

			context.AvailableSlots.AddRange(slots);
			await context.SaveChangesAsync();
		}
	}
}
