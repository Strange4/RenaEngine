// AI contribution: Above 50% AI-generated code
using Rena.Generator;
using Rena.Server.DockerManager;

namespace Rena.Tests.Unit;

[TestFixture]
[Category("Unit")]
public class LanguageFactoryTests
{
    public static readonly (string LanguageName, Type Factory, Type Generator, Type Strategy)[] Types =
        [
            (TypescriptSDKGenerator.LanguageName, typeof(TypeScriptLanguageFactory), typeof(TypescriptSDKGenerator), typeof(TypeScriptDockerBuildContextStrategy))
        ];

    public static IEnumerable<TestCaseData> Cases =>
        Types.Select(e => new TestCaseData(e.LanguageName)
        {
            TypeArgs = [e.Factory, e.Generator, e.Strategy]
        });
    
    [TestCaseSource(nameof(Cases))]
    public void SupportedLanguageFactories_ContainsOnlySupportedLanguages<TFactory, TGenerator, TStrategy>(string _)
    {
        IReadOnlyList<ILanguageFactory> factories = ILanguageFactory.SupportedLanguageFactories;

        Assert.That(factories.Select(factory => factory.LanguageName), Is.EqualTo(SDKBuilder.AvailableLanguageGenerators()));
        Assert.That(factories, Has.Some.TypeOf<TFactory>());
    }

    [TestCaseSource(nameof(Cases))]
    public void LanguageFactory_CreatesBuildContextStrategy<TFactory, TGenerator, TStrategy>(string languageName)
    {
        ILanguageFactory factory = ILanguageFactory.SupportedLanguageFactories
            .First(factory => factory is TFactory);
        IDockerBuildContextStrategy strategy = factory.CreateBuildContextStrategy();

        Assert.That(factory, Is.TypeOf<TFactory>());
        Assert.That(factory.LanguageName, Is.EqualTo(languageName));
        Assert.That(strategy, Is.TypeOf<TStrategy>());
        Assert.That(strategy.LanguageName, Is.EqualTo(languageName));
    }

    [TestCaseSource(nameof(Cases))]
    public void LanguageFactory_CreatesSDKGenerator<TFactory, TGenerator, TStrategy>(string languageName)
    {
        RenaOptions options = new() { TSProtoPath = "ts-proto" };

        ILanguageFactory factory = ILanguageFactory.SupportedLanguageFactories
            .First(factory => factory is TFactory);
        ILanguageSDKGenerator generator = factory.CreateSDKGenerator(options);

        Assert.That(generator, Is.TypeOf<TGenerator>());
        Assert.That(generator.LanguageName, Is.EqualTo(languageName));
    }
}
