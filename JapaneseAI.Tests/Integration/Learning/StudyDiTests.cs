using JapaneseAI.Auth.Tests;
using JapaneseAI.BLL.Services;
using Microsoft.Extensions.DependencyInjection;

namespace JapaneseAI.Tests.Integration.Learning;
[Collection("Auth")]
[Trait("Category", "Integration")]
public sealed class StudyDiTests
{
    [AuthDatabaseFact]
    public void ProgramResolvesAllFeatureServicesAndControllers()
    {
        using var factory = new AuthFactory();
        using var scope = factory.Services.CreateScope();
        foreach (var name in new[]
        {
            "Dashboard",
            "LearningSettings",
            "Notebook",
            "PersonalReading",
            "Srs",
            "Quiz"
        }

        )
        {
            var contract = typeof(AccountService).Assembly.GetType("JapaneseAI.BLL.Interfaces.I" + name + "Service")!;
            Assert.NotNull(scope.ServiceProvider.GetRequiredService(contract));
            var controller = typeof(JapaneseAI.Api.ApiAssemblyMarker).Assembly.GetType("JapaneseAI.Api.Controllers." + name + "Controller")!;
            Assert.NotNull(ActivatorUtilities.CreateInstance(scope.ServiceProvider, controller));
        }
    }
}
