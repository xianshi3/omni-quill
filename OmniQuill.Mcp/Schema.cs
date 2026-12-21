namespace OmniQuill.Mcp;

/// <summary>Small helpers to build JSON Schema objects for MCP tool definitions.</summary>
internal static class Schema
{
    public static Dictionary<string, object?> Str(string? description = null)
    {
        var d = new Dictionary<string, object?> { ["type"] = "string" };
        if (description != null) d["description"] = description;
        return d;
    }

    public static Dictionary<string, object?> Num(string? description = null)
    {
        var d = new Dictionary<string, object?> { ["type"] = "number" };
        if (description != null) d["description"] = description;
        return d;
    }

    public static Dictionary<string, object?> Bool(string? description = null)
    {
        var d = new Dictionary<string, object?> { ["type"] = "boolean" };
        if (description != null) d["description"] = description;
        return d;
    }

    public static Dictionary<string, object?> Enum(IEnumerable<string> values, string description)
    {
        var d = new Dictionary<string, object?>
        {
            ["type"] = "string",
            ["enum"] = values.ToArray(),
            ["description"] = description,
        };
        return d;
    }

    public static Dictionary<string, object?> StrOrStrings(string description) => new()
    {
        ["description"] = description,
        ["oneOf"] = new object[]
        {
            new Dictionary<string, object?> { ["type"] = "string" },
            new Dictionary<string, object?>
            {
                ["type"] = "array",
                ["items"] = new Dictionary<string, object?> { ["type"] = "string" },
            },
        },
    };

    public static Dictionary<string, object?> Arr(Dictionary<string, object?> items, string? description = null)
    {
        var d = new Dictionary<string, object?> { ["type"] = "array", ["items"] = items };
        if (description != null) d["description"] = description;
        return d;
    }

    public static Dictionary<string, object?> Obj(
        Dictionary<string, object?> properties,
        string? description = null,
        string[]? required = null,
        bool additionalProperties = false)
    {
        var d = new Dictionary<string, object?>
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["additionalProperties"] = additionalProperties,
        };
        if (required is { Length: > 0 }) d["required"] = required;
        if (description != null) d["description"] = description;
        return d;
    }

    public static Dictionary<string, object?> AnyObject(string description) => new()
    {
        ["type"] = "object",
        ["description"] = description,
        ["additionalProperties"] = true,
    };

    public static Dictionary<string, object?> StringMap(string description) => new()
    {
        ["type"] = "object",
        ["description"] = description,
        ["additionalProperties"] = new Dictionary<string, object?> { ["type"] = "string" },
    };
}
