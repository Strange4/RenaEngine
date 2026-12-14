// AI contribution: No substantial AI-generated code
using Rena.Server.DockerManager;

namespace Rena.Generator;

internal interface ILanguageFactory
{
    public static IReadOnlyList<ILanguageFactory> SupportedLanguageFactories { get; } =
        Array.AsReadOnly<ILanguageFactory>([new TypeScriptLanguageFactory()]);

    public string LanguageName { get; }

    public IDockerBuildContextStrategy CreateBuildContextStrategy();

    public ILanguageSDKGenerator CreateSDKGenerator(RenaOptions options);
}

internal sealed class TypeScriptLanguageFactory : ILanguageFactory
{
    public string LanguageName => TypescriptSDKGenerator.LanguageName;

    public IDockerBuildContextStrategy CreateBuildContextStrategy()
    {
        return new TypeScriptDockerBuildContextStrategy();
    }

    public ILanguageSDKGenerator CreateSDKGenerator(RenaOptions options)
    {
        return new TypescriptSDKGenerator(options.TSProtoPath);
    }
}
