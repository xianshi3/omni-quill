using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.ReactiveUI;
using OmniQuill.Mcp;
using System;

namespace OmniQuill
{
    class Program
    {
        // 初始化 Avalonia 应用；传入 --mcp 时以 stdio MCP 服务器模式运行
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length > 0 && string.Equals(args[0], "--mcp", StringComparison.OrdinalIgnoreCase))
            {
                Environment.ExitCode = McpServerHost.RunAsync(args).GetAwaiter().GetResult();
                return;
            }

            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }

        // 配置 Avalonia 应用
        public static AppBuilder BuildAvaloniaApp()
            => AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .LogToTrace()
                .UseReactiveUI();
    }
}
