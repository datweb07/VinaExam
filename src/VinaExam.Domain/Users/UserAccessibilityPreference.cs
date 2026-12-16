using VinaExam.Domain.Common;

namespace VinaExam.Domain.Users;

/// <summary>
/// Per-user accessibility preferences persisted server-side (Phase 7.1).
/// Strictly scoped to the authenticated user; never affects grading or exam timers.
/// </summary>
public sealed class UserAccessibilityPreference : Entity, ITenantEntity, IAuditableEntity
{
    public static readonly string[] AllowedFontScales = ["sm", "md", "lg"];
    public static readonly string[] AllowedLineHeights = ["normal", "relaxed", "loose"];

    private UserAccessibilityPreference()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string FontScale { get; private set; } = "md";

    public bool HighContrast { get; private set; }

    public bool ReducedMotion { get; private set; }

    public string LineHeight { get; private set; } = "normal";

    public bool KeyboardShortcutsEnabled { get; private set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static UserAccessibilityPreference Create(
        Guid userId,
        string fontScale,
        bool highContrast,
        bool reducedMotion,
        string lineHeight,
        bool keyboardShortcutsEnabled)
    {
        var pref = new UserAccessibilityPreference { UserId = userId };
        pref.Update(fontScale, highContrast, reducedMotion, lineHeight, keyboardShortcutsEnabled);
        return pref;
    }

    public void Update(
        string fontScale,
        bool highContrast,
        bool reducedMotion,
        string lineHeight,
        bool keyboardShortcutsEnabled)
    {
        var normalizedScale = (fontScale ?? string.Empty).Trim().ToLowerInvariant();
        if (!AllowedFontScales.Contains(normalizedScale))
        {
            throw new DomainException($"Invalid fontScale '{fontScale}'. Allowed values: sm, md, lg.");
        }

        var normalizedLineHeight = (lineHeight ?? string.Empty).Trim().ToLowerInvariant();
        if (!AllowedLineHeights.Contains(normalizedLineHeight))
        {
            throw new DomainException($"Invalid lineHeight '{lineHeight}'. Allowed values: normal, relaxed, loose.");
        }

        FontScale = normalizedScale;
        HighContrast = highContrast;
        ReducedMotion = reducedMotion;
        LineHeight = normalizedLineHeight;
        KeyboardShortcutsEnabled = keyboardShortcutsEnabled;
    }
}
