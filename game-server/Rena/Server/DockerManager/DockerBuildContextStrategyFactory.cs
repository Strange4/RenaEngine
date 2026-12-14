using Rena.Generator;

namespace Rena.Server.DockerManager;

internal abstract class DockerBuildContextStrategyFactory
{
    public abstract string LanguageName { get; }

    public abstract IDockerBuildContextStrategy CreateStrategy();

    public static IReadOnlyList<DockerBuildContextStrategyFactory> CreateForAvailableLanguages()
    {
        return SDKBuilder.AvailableLanguageGenerators().Select(CreateForLanguage).ToArray();
    }

    public static DockerBuildContextStrategyFactory CreateForLanguage(string languageName)
    {
        if (languageName == TypescriptSDKGenerator.LanguageName)
            return new TypeScriptDockerBuildContextStrategyFactory();

        throw new NotSupportedException($"No Docker build context strategy factory is available for language '{languageName}'.");
    }
}

internal sealed class TypeScriptDockerBuildContextStrategyFactory : DockerBuildContextStrategyFactory
{
    public override string LanguageName => TypescriptSDKGenerator.LanguageName;

    public override IDockerBuildContextStrategy CreateStrategy()
    {
        return new TypeScriptDockerBuildContextStrategy();
    }
}
