using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using OmniQuill.Resume;

namespace OmniQuill.Mcp;

/// <summary>
/// Minimal Model Context Protocol server over stdio (newline-delimited JSON-RPC 2.0).
/// Implements initialize, ping, tools/list and tools/call without external dependencies.
/// </summary>
public static class McpServerHost
{
    private static readonly JsonSerializerOptions OutgoingJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    private static readonly string[] SupportedProtocolVersions =
    {
        "2025-06-18", "2025-03-26", "2024-11-05", "2024-10-07",
    };

    public static async Task<int> RunAsync(string[] args)
    {
        string? dataDir = null;
        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg == "--data-dir" && i + 1 < args.Length)
            {
                dataDir = args[i + 1];
                i++;
            }
            else if (arg.StartsWith("--data-dir=", StringComparison.Ordinal))
            {
                dataDir = arg["--data-dir=".Length..];
            }
        }

        ResumeStore store;
        try
        {
            store = new ResumeStore(dataDir);
            store.EnsureDirectory();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[omniquill-mcp] failed to prepare data directory: {ex.Message}");
            return 1;
        }

        var tools = new ResumeMcpTools(store);
        Console.Error.WriteLine($"[omniquill-mcp] data dir: {store.DataDir}");

        var input = new StreamReader(
            Console.OpenStandardInput(),
            new UTF8Encoding(false),
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 8192,
            leaveOpen: true);
        var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false))
        {
            AutoFlush = true,
            NewLine = "\n",
        };

        string? line;
        while ((line = await input.ReadLineAsync()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(line);
            }
            catch (JsonException ex)
            {
                await WriteErrorAsync(output, null, -32700, "Parse error: " + ex.Message);
                continue;
            }

            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) continue;
                if (!root.TryGetProperty("method", out var methodElement) || methodElement.ValueKind != JsonValueKind.String) continue;
                var method = methodElement.GetString() ?? "";
                var hasId = root.TryGetProperty("id", out var idElement);
                if (!hasId) continue; // notifications (initialized, cancelled, ...) need no response

                JsonElement parameters = default;
                if (root.TryGetProperty("params", out var paramsElement) && paramsElement.ValueKind == JsonValueKind.Object)
                    parameters = paramsElement;

                try
                {
                    switch (method)
                    {
                        case "initialize":
                            await WriteResultAsync(output, idElement, HandleInitialize(parameters));
                            break;
                        case "ping":
                            await WriteResultAsync(output, idElement, new JsonObject());
                            break;
                        case "tools/list":
                            await WriteResultAsync(output, idElement, new JsonObject { ["tools"] = tools.BuildToolList() });
                            break;
                        case "tools/call":
                            await WriteResultAsync(output, idElement, await HandleToolCallAsync(tools, parameters));
                            break;
                        case "resources/list":
                            await WriteResultAsync(output, idElement, new JsonObject { ["resources"] = new JsonArray() });
                            break;
                        case "prompts/list":
                            await WriteResultAsync(output, idElement, new JsonObject { ["prompts"] = new JsonArray() });
                            break;
                        default:
                            await WriteErrorAsync(output, idElement, -32601, $"Method not found: {method}");
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"[omniquill-mcp] {method} failed: {ex}");
                    await WriteErrorAsync(output, idElement, -32603, ex.Message);
                }
            }
        }
        return 0;
    }

    private static JsonObject HandleInitialize(JsonElement parameters)
    {
        string? requested = null;
        if (parameters.ValueKind == JsonValueKind.Object &&
            parameters.TryGetProperty("protocolVersion", out var pv) &&
            pv.ValueKind == JsonValueKind.String)
            requested = pv.GetString();

        var version = !string.IsNullOrEmpty(requested) && SupportedProtocolVersions.Contains(requested)
            ? requested!
            : "2024-11-05";

        return new JsonObject
        {
            ["protocolVersion"] = version,
            ["capabilities"] = new JsonObject
            {
                ["tools"] = new JsonObject(),
            },
            ["serverInfo"] = new JsonObject
            {
                ["name"] = "omniquill-resume",
                ["version"] = "1.1.0",
            },
            ["instructions"] =
                "OmniQuill Resume MCP server. Call get_resume_schema first, then list_resumes before creating a resume. " +
                "Use create_resume / update_resume with structured fields (arrays of strings become bullet points; never hand-write HTML). " +
                "After editing, use optimize_resume to polish the result: mode 'one_page' fits it onto a single printed page (verified with the PDF exporter), " +
                "'beautify' applies recommended typography, 'format' cleans formatting and 'condense' trims redundant bullets. " +
                "Resumes are stored as JSON files in the shared resume folder and the OmniQuill desktop app (Resume Studio) picks up changes within about 2 seconds. " +
                "Do not invent facts; ask the user for missing employers, dates, degrees, metrics or contact details.",
        };
    }

    private static async Task<JsonObject> HandleToolCallAsync(ResumeMcpTools tools, JsonElement parameters)
    {
        if (parameters.ValueKind != JsonValueKind.Object ||
            !parameters.TryGetProperty("name", out var nameElement) ||
            nameElement.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException("tools/call requires params.name.");
        }
        var name = nameElement.GetString() ?? "";
        JsonElement args = default;
        if (parameters.TryGetProperty("arguments", out var argsElement) && argsElement.ValueKind == JsonValueKind.Object)
            args = argsElement;

        ToolCallResult result;
        try
        {
            result = await tools.CallAsync(name, args);
        }
        catch (Exception ex) when (ex is ResumeStoreException or JsonException or InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            result = ToolCallResult.Error(ex.Message);
        }

        var content = new JsonArray
        {
            new JsonObject
            {
                ["type"] = "text",
                ["text"] = result.Text,
            },
        };
        var payload = new JsonObject { ["content"] = content };
        if (result.IsError) payload["isError"] = true;
        return payload;
    }

    private static async Task WriteResultAsync(StreamWriter output, JsonElement id, JsonNode result)
    {
        var response = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = IdToNode(id),
            ["result"] = result,
        };
        await output.WriteLineAsync(response.ToJsonString(OutgoingJsonOptions));
    }

    private static async Task WriteErrorAsync(StreamWriter output, JsonElement? id, int code, string message)
    {
        var response = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id.HasValue ? IdToNode(id.Value) : null,
            ["error"] = new JsonObject
            {
                ["code"] = code,
                ["message"] = message,
            },
        };
        await output.WriteLineAsync(response.ToJsonString(OutgoingJsonOptions));
    }

    private static JsonNode? IdToNode(JsonElement id) => id.ValueKind switch
    {
        JsonValueKind.String => JsonValue.Create(id.GetString()),
        JsonValueKind.Number => JsonNode.Parse(id.GetRawText()),
        JsonValueKind.Null => null,
        _ => JsonNode.Parse(id.GetRawText()),
    };
}
