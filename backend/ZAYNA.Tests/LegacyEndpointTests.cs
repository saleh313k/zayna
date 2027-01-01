using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Zayna.API.Filters;

namespace ZAYNA.Tests
{
    public class LegacyEndpointTests
    {
        private static IActionResult? Run(string? setting)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { [LegacyEndpointAttribute.SettingName] = setting })
                .Build();
            var services = new ServiceCollection().AddSingleton<IConfiguration>(configuration).BuildServiceProvider();
            var context = new ResourceExecutingContext(
                new ActionContext(new DefaultHttpContext { RequestServices = services }, new RouteData(), new ActionDescriptor()),
                new List<IFilterMetadata>(), new List<IValueProviderFactory>());

            new LegacyEndpointAttribute().OnResourceExecuting(context);
            return context.Result;
        }

        [Theory]
        [InlineData(null)]
        [InlineData("false")]
        public void Legacy_endpoints_are_off_by_default(string? setting) => Assert.IsType<NotFoundResult>(Run(setting));

        [Fact]
        public void They_can_be_switched_back_on() => Assert.Null(Run("true"));
    }
}
