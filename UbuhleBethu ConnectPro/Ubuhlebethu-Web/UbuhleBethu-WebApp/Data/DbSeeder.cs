using Microsoft.AspNetCore.Identity;
using UbuhlebethuConnectPro.Core.Models;
using System.Threading.Tasks;
using System.Linq;

namespace UbuhlebethuConnectPro.WebApp.Data
{
    public static class DbSeeder
    {
        public static async Task SeedRolesAndUsersAsync(IServiceProvider serviceProvider)
        {
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            string[] roles = { "Admin", "Office", "Client", "Manager", "MobileWorker" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            var users = new (string username, string email, string password, string role)[]
            {
                ("admin", "admin@ubuhlebethu.com", "Admin@ConnectPro123!", "Admin"),
                ("office", "office@ubuhlebethu.com", "Office@ConnectPro123!", "Office"),
                ("client", "client@ubuhlebethu.com", "Client@ConnectPro123!", "Client"),
                ("manager", "manager@ubuhlebethu.com", "Manager@ConnectPro123!", "Manager")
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
