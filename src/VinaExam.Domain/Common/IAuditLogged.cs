namespace VinaExam.Domain.Common;

/// <summary>
/// Marker interface for sensitive entities whose Create, Update, and Delete mutations are
/// automatically recorded in the audit log with before/after snapshots.
/// </summary>
public interface IAuditLogged;

/// <summary>
/// Prevents a property's value from being written into audit log snapshots (e.g. password hashes).
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class AuditMaskedAttribute : Attribute;
