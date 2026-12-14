// AI contribution: No substantial AI-generated code
using Rena.GameEngine;

namespace Rena.Generator;

internal class SDKBuilder
{
    private static readonly IReadOnlyList<ILanguageFactory> SupportedLanguageFactories = Array.AsReadOnly<ILanguageFactory>([
        new TypeScriptLanguageFactory(),
    ]);

    public static async Task BuildAll<G, S, A>(RenaOptions options)
        where G : IGame<S, A>, new()
        where S : class
        where A : class
    {
        foreach (ILanguageFactory factory in SupportedLanguageFactories)
        {
            ILanguageSDKGenerator generator = factory.CreateSDKGenerator(options);
            string zipName = Path.GetFullPath(Path.Combine(options.GenerationDirectory, generator.LanguageName + ".zip"));
            await SDKGenerator<S, A>.GenerateSDK(options.GenerationDirectory, zipName, generator);
        }
    }

    public static IReadOnlyList<string> AvailableLanguageGenerators()
    {
        return SupportedLanguageFactories.Select(factory => factory.LanguageName).ToArray();
    }

    public static IReadOnlyList<ILanguageFactory> AvailableLanguageFactories() => SupportedLanguageFactories;
}
