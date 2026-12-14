using Rena.Generator;
using Rena.Server.DockerManager;

namespace Rena.Tests.Unit;

[TestFixture]
[Category("Unit")]
public class DockerBuildContextStrategyFactoryTests
{
    [Test]
    public void CreateForAvailableLanguages_CreatesFactoriesForEveryAvailableLanguage()
    {
        IReadOnlyList<DockerBuildContextStrategyFactory> factories = DockerBuildContextStrategyFactory.CreateForAvailableLanguages();

        Assert.That(factories.Select(factory => factory.LanguageName), Is.EqualTo(SDKBuilder.AvailableLanguageGenerators()));
        Assert.That(factories.Single(), Is.TypeOf<TypeScriptDockerBuildContextStrategyFactory>());
    }

    [Test]
    public void CreateForLanguage_CreatesFactoryThatBuildsTypeScriptStrategy()
    {
        DockerBuildContextStrategyFactory factory = DockerBuildContextStrategyFactory.CreateForLanguage(TypescriptSDKGenerator.LanguageName);
        IDockerBuildContextStrategy strategy = factory.CreateStrategy();

        Assert.That(factory, Is.TypeOf<TypeScriptDockerBuildContextStrategyFactory>());
        Assert.That(factory.LanguageName, Is.EqualTo(TypescriptSDKGenerator.LanguageName));
        Assert.That(strategy, Is.TypeOf<TypeScriptDockerBuildContextStrategy>());
        Assert.That(strategy.LanguageName, Is.EqualTo(TypescriptSDKGenerator.LanguageName));
    }

    [Test]
    public void CreateForLanguage_ThrowsForUnsupportedLanguage()
    {
        Assert.Throws<NotSupportedException>(() => DockerBuildContextStrategyFactory.CreateForLanguage("java"));
    }
}
