using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using ContractTracker.Application.Contracts;
using ContractTracker.Desktop.Localization;
using ContractTracker.Domain.Contracts;
using ContractTracker.Domain.Localization;

namespace ContractTracker.Desktop.ViewModels;

/// <summary>
/// Anzeige des Änderungsprotokolls in der App-Sprache. Gespeichert wird das Protokoll
/// unverändert auf Deutsch (Feld- und Aktionsnamen, „ja"/„nein", Dauern, Kartenangaben);
/// übersetzt wird nur beim Anzeigen. Unbekannte Werte erscheinen so, wie sie gespeichert sind.
/// </summary>
public static class ChangeLogText
{
    // Schlüssel: Feldnamen aus SqliteContractRepository.DescribeChanges und „Datei" aus dem Anhangspeicher.
    private static readonly Dictionary<string, string> FieldKeys = new(StringComparer.Ordinal)
    {
        ["Status"] = "Log_Field_Status",
        ["Laufzeitbeginn"] = "Log_Field_TermStart",
        ["Laufzeitende"] = "Log_Field_TermEnd",
        ["Unbefristet"] = "Log_Field_OpenEnded",
        ["Kündigungsfrist"] = "Log_Field_NoticePeriod",
        ["Bezug der Kündigungsfrist"] = "Log_Field_NoticeReference",
        ["Bezugsdatum"] = "Log_Field_NoticeReferenceDate",
        ["Verlängerungsart"] = "Log_Field_RenewalType",
        ["Verlängerungsdauer"] = "Log_Field_RenewalPeriod",
        ["Manueller Kündigungstermin"] = "Log_Field_ManualDeadline",
        ["Begründung manueller Termin"] = "Log_Field_ManualReason",
        ["Garantiebeginn"] = "Log_Field_WarrantyStart",
        ["Garantieende"] = "Log_Field_WarrantyEnd",
        ["Zahlungsart"] = "Log_Field_PaymentMethod",
        ["Karte"] = "Log_Field_Card",
    };

    private static readonly Dictionary<string, string> ActionKeys = new(StringComparer.Ordinal)
    {
        ["Erstellt"] = "Log_Action_Created",
        ["Geändert"] = "Log_Action_Changed",
        ["Datei hinzugefügt"] = "Log_Action_FileAdded",
        ["Datei entfernt"] = "Log_Action_FileRemoved",
    };

    public const string FileField = "Datei";

    public static string Describe(ChangeLogEntry entry)
    {
        var time = entry.TimestampUtc.ToLocalTime().ToString("g", TextCulture.Current);
        var text = entry.Field switch
        {
            null => $"{time} · {Action(entry.Action)}",
            FileField => $"{time} · {Action(entry.Action)}: {entry.NewValue ?? entry.OldValue}",
            _ => $"{time} · {Field(entry.Field)}: {Value(entry.Field, entry.OldValue)} → {Value(entry.Field, entry.NewValue)}",
        };
        text += $" · {entry.ComputerName}";
        if (!string.IsNullOrWhiteSpace(entry.Reason))
        {
            text += DesktopTexts.Format("Log_Reason", entry.Reason);
        }

        return text;
    }

    public static string Field(string field) =>
        FieldKeys.TryGetValue(field, out var key) ? DesktopTexts.Get(key) : field;

    public static string Action(string action) =>
        ActionKeys.TryGetValue(action, out var key) ? DesktopTexts.Get(key) : action;

    /// <summary>
    /// Gespeicherte Werte sind ISO-Daten, Enum-Namen oder deutsche Texte aus
    /// <see cref="TextCulture.German"/>; nur diese bekannten Formen werden übersetzt.
    /// </summary>
    public static string Value(string field, string? value)
    {
        if (value is null)
        {
            return DesktopTexts.Get("Log_Empty");
        }

        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return Labels.Date(date);
        }

        switch (field)
        {
            case "Unbefristet":
                return value switch
                {
                    "ja" => DesktopTexts.Get("Log_Yes"),
                    "nein" => DesktopTexts.Get("Log_No"),
                    _ => value,
                };
            case "Kündigungsfrist" or "Verlängerungsdauer":
                return ParseGermanDuration(value)?.ToText(TextCulture.Current) ?? value;
            case "Karte":
                return TranslateCard(value);
        }

        // Enum.TryParse akzeptiert auch Zahlen; Protokollwerte sind aber immer Namen.
        if (value.Length == 0 || !char.IsLetter(value[0]))
        {
            return value;
        }

        if (Enum.TryParse<ContractStatus>(value, out var status) && Enum.IsDefined(status))
        {
            return Labels.Status(status);
        }

        if (Enum.TryParse<NoticeReference>(value, out var reference) && Enum.IsDefined(reference))
        {
            return Labels.Reference(reference);
        }

        if (Enum.TryParse<PaymentMethod>(value, out var payment) && Enum.IsDefined(payment))
        {
            return Labels.Payment(payment);
        }

        if (Enum.TryParse<RenewalType>(value, out var renewal) && Enum.IsDefined(renewal))
        {
            return Labels.Renewal(renewal);
        }

        return value;
    }

    /// <summary>Erkennt „3 Monate", „1 Jahr" usw. genau so, wie die Domäne sie auf Deutsch schreibt.</summary>
    private static Duration? ParseGermanDuration(string value)
    {
        var match = Regex.Match(value, "^([0-9]+) ", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        if (!match.Success || !int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            return null;
        }

        foreach (var unit in Enum.GetValues<TimeUnit>())
        {
            var candidate = new Duration(amount, unit);
            if (string.Equals(candidate.ToText(TextCulture.German), value, StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Übersetzt „Karte ohne Angaben" und den Teil „gültig bis MM/JJJJ"; Marke und Ziffern bleiben.</summary>
    private static string TranslateCard(string value)
    {
        if (string.Equals(value, DomainTexts.GetIn("Card.Empty", TextCulture.German), StringComparison.Ordinal))
        {
            return DomainTexts.Get("Card.Empty");
        }

        var pattern = Regex.Escape(DomainTexts.GetIn("Card.ValidUntil", TextCulture.German))
            .Replace(@"\{0}", "(?<month>[0-9]{2})", StringComparison.Ordinal)
            .Replace(@"\{1}", "(?<year>[0-9]{4})", StringComparison.Ordinal);
        return Regex.Replace(
            value,
            pattern,
            match => DomainTexts.Format("Card.ValidUntil", match.Groups["month"].Value, match.Groups["year"].Value),
            RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));
    }
}
