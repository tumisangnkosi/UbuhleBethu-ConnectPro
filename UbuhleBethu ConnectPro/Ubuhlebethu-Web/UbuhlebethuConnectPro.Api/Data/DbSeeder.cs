using Microsoft.AspNetCore.Identity;
using UbuhlebethuConnectPro.Core.Models;

namespace UbuhlebethuConnectPro.Api.Data
{
    public static class DbSeeder
    {
        public static async Task SeedRolesAndUsersAsync(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            string[] roles = { "Admin", "Office", "SiteManager", "FieldWorker", "Manager", "Executive", "Client", "MobileWorker" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            var users = new (string username, string email, string password, string role)[]
            {
                ("St10456109", "St10456109@myemeris.edu.za", "Student!10456109", "Admin"),
                ("St10384345", "St10384345@myemeris.edu.za", "Student!10384345", "Office"),
                ("St10450570", "St10450570@myemeris.edu.za", "Student!10450570", "SiteManager"),
                ("St10461617", "St10461617@myemeris.edu.za", "Student!10461617", "FieldWorker"),
                ("St10377354", "St10377354@myemeris.edu.za", "Student!10377354", "Manager"),
                ("St10452632", "St10452632@myemeris.edu.za", "Student!10452632", "Client"),
                ("admin", "admin@connectpro.local", "Admin@ConnectPro123!", "Admin"),
                ("office", "office@connectpro.local", "Office@ConnectPro123!", "Office"),
                ("client", "client@connectpro.local", "Client@ConnectPro123!", "Client"),
                ("manager", "manager@connectpro.local", "Manager@ConnectPro123!", "Management"),
                ("site", "site@connectpro.local", "Site@ConnectPro123!", "SiteManager")
            };

            foreach (var u in users)
            {
                var user = await userManager.FindByNameAsync(u.username);
                if (user == null)
                {
                    var newUser = new ApplicationUser
                    {
                        UserName = u.username,
                        Email = u.email,
                        EmailConfirmed = true,
                        IsSuperAdmin = (u.role == "Admin")
                    };

                    var result = await userManager.CreateAsync(newUser, u.password);
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(newUser, u.role);
                    }
                }
                else
                {
                    if (!await userManager.IsInRoleAsync(user, u.role))
                    {
                        await userManager.AddToRoleAsync(user, u.role);
                    }
                }
            }
        }
    }
}
