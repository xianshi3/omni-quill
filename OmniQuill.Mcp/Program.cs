namespace OmniQuill.Mcp;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        return await McpServerHost.RunAsync(args);
    }
}
