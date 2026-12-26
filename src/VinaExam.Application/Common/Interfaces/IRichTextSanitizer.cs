namespace VinaExam.Application.Common.Interfaces;

/// <summary>Removes scripts, event handlers and unknown tags from HTML written in the content editor.</summary>
public interface IRichTextSanitizer
{
    string? Sanitize(string? html);
}
