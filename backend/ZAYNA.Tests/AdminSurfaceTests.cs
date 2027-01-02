using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Xunit;
using Zayna.API.Controllers;
using ZAYNA.API.Controllers;

namespace ZAYNA.Tests
{
    public class AdminSurfaceTests
    {
        [Fact]
        public void Every_admin_route_requires_the_admin_role()
        {
            var admin = typeof(AdminClaimsController).Assembly.GetTypes()
                .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && t.Name.StartsWith("Admin"))
                .ToList();

            Assert.NotEmpty(admin);
            Assert.All(admin, controller =>
            {
                var attributes = controller.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>();
                Assert.Contains(attributes, a => a.Roles == "Admin");
                Assert.DoesNotContain(controller.GetMethods(),
                    m => m.GetCustomAttributes(typeof(AllowAnonymousAttribute), true).Length > 0);
            });
        }

        // The claim phone call relies on the listing's number: nothing public may edit a listing.
        [Fact]
        public void The_public_directory_is_read_only()
        {
            var verbs = typeof(PublicSalonsController).GetMethods()
                .SelectMany(m => m.GetCustomAttributes(typeof(HttpMethodAttribute), true).Cast<HttpMethodAttribute>())
                .SelectMany(a => a.HttpMethods)
                .Distinct()
                .ToArray();

            Assert.Equal(new[] { "GET" }, verbs);
        }
    }
}
