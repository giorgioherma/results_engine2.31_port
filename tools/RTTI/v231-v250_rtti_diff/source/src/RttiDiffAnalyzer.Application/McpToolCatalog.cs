namespace RttiDiffAnalyzer.Cli.Integration.Mcp;

public static class McpToolCatalog
{
    public static IReadOnlyList<string> Names { get; } = Array.AsReadOnly(new[]
    {
        "get_server_status", "list_allowed_folders", "list_dumps", "validate_dump", "list_reports",
        "get_report_summary", "search_changes", "list_affected_owners", "get_change_details", "get_entity_context",
        "get_source_fragments", "compare_dumps", "get_job_status", "cancel_job", "export_context_pack",
    });
}
