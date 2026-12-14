// AI contribution: Above 50% AI-generated code
using Rena.Generator;
using Rena.Server.DockerManager;

namespace Rena.Tests.Unit;

[TestFixture]
[Category("Unit")]
public class LanguageFactoryTests
{
    [Test]
    public void SupportedLanguageFactories_ContainsOnlySupportedLanguages()
    {
        IReadOnlyList<ILanguageFactory> factories = ILanguageFactory.SupportedLanguageFactories;

        Assert.That(factories.Select(factory => factory.LanguageName), Is.EqualTo(SDKBuilder.AvailableLanguageGenerators()));
        Assert.That(factories.Single(), Is.TypeOf<TypeScriptLanguageFactory>());
    }

    [Test]
    public void TypeScriptLanguageFactory_CreatesBuildContextStrategy()
    {
        ILanguageFactory factory = ILanguageFactory.SupportedLanguageFactories.Single();
        IDockerBuildContextStrategy strategy = factory.CreateBuildContextStrategy();

        Assert.That(factory, Is.TypeOf<TypeScriptLanguageFactory>());
        Assert.That(factory.LanguageName, Is.EqualTo(TypescriptSDKGenerator.LanguageName));
        Assert.That(strategy, Is.TypeOf<TypeScriptDockerBuildContextStrategy>());
        Assert.That(strategy.LanguageName, Is.EqualTo(TypescriptSDKGenerator.LanguageName));
    }

    [Test]
    public void TypeScriptLanguageFactory_CreatesSDKGenerator()
    {
        RenaOptions options = new() { TSProtoPath = "ts-proto" };

        ILanguageSDKGenerator generator = ILanguageFactory.SupportedLanguageFactories.Single().CreateSDKGenerator(options);

        Assert.That(generator, Is.TypeOf<TypescriptSDKGenerator>());
        Assert.That(generator.LanguageName, Is.EqualTo(TypescriptSDKGenerator.LanguageName));
    }
}
