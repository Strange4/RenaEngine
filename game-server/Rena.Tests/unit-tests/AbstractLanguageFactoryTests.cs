// AI contribution: Above 50% AI-generated code
using Rena.Generator;
using Rena.Server.DockerManager;

namespace Rena.Tests.Unit;

[TestFixture]
[Category("Unit")]
public class AbstractLanguageFactoryTests
{
    [Test]
    public void AvailableLanguageFactories_ContainsOnlySupportedLanguages()
    {
        IReadOnlyList<ILanguageFactory> factories = SDKBuilder.AvailableLanguageFactories();

        Assert.That(factories.Select(factory => factory.LanguageName), Is.EqualTo(SDKBuilder.AvailableLanguageGenerators()));
        Assert.That(factories.Single(), Is.TypeOf<TypeScriptLanguageFactory>());
    }

    [Test]
    public void TypeScriptLanguageFactory_CreatesBuildContextStrategy()
    {
        ILanguageFactory factory = SDKBuilder.AvailableLanguageFactories().Single();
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

        ILanguageSDKGenerator generator = SDKBuilder.AvailableLanguageFactories().Single().CreateSDKGenerator(options);

        Assert.That(generator, Is.TypeOf<TypescriptSDKGenerator>());
        Assert.That(generator.LanguageName, Is.EqualTo(TypescriptSDKGenerator.LanguageName));
    }
}
