namespace EHealth.McpServer.Tools.Models;

// The PDF of one document record, as base64.
public sealed record RecordDocument(string RecordId, string PdfBase64);
