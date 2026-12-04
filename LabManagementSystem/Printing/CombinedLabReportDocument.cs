using System;
using System.Collections.Generic;
using System.Linq;
using LabManagementSystem.Common;
using LabManagementSystem.Enums;
using LabManagementSystem.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LabManagementSystem.Printing
{
    /// <summary>
    /// Combined Multi-Test Laboratory Report Document (A4, Body-Only for Pre-Printed Stationery).
    /// - Zero generated Header, logo, lab name, or patient/visit header.
    /// - Zero generated Footer or page numbers.
    /// - Reserves configurable top and bottom margins for pre-printed paper Header and Footer.
    /// - Renders ONLY the selected test sections and their laboratory results inside the Body.
    /// </summary>
    public class CombinedLabReportDocument : IDocument
    {
        private readonly ConsolidatedVisitReportDto _report;
        private readonly List<ConsolidatedTestDto> _selectedTests;
        private readonly float _topMarginCm;
        private readonly float _bottomMarginCm;

        public CombinedLabReportDocument(
            ConsolidatedVisitReportDto report,
            IEnumerable<ConsolidatedTestDto> selectedTests,
            float topMarginCm = 3.2f,
            float bottomMarginCm = 2.8f)
        {
            _report = report ?? throw new ArgumentNullException(nameof(report));
            _selectedTests = selectedTests?.ToList() ?? throw new ArgumentNullException(nameof(selectedTests));
            _topMarginCm = topMarginCm;
            _bottomMarginCm = bottomMarginCm;

            if (_selectedTests.Count == 0)
                throw new InvalidOperationException("At least one test must be selected to generate a combined report.");

            // Validate integrity: ensure all selected tests belong to this report's visit
            var validIds = _report.Tests.Select(t => t.VisitLabId).ToHashSet();
            if (_report.Tests.Count > 0 && _selectedTests.Any(t => !validIds.Contains(t.VisitLabId)))
            {
                throw new InvalidOperationException("Selected tests do not match the specified visit.");
            }
        }

        public DocumentMetadata GetMetadata() => new DocumentMetadata
        {
            Title = $"Combined Lab Report - {_report.PatientName} - Visit #{_report.VisitId}",
            Author = "Clinical Laboratory",
            Subject = "Combined Medical Laboratory Test Results",
            Creator = "Laboratory Information System"
        };

        public void Compose(IDocumentContainer container)
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                // Safe margins for pre-printed clinic letterhead paper:
                // Top margin clears the pre-printed Header; bottom margin clears the pre-printed Footer.
                page.MarginTop(_topMarginCm, Unit.Centimetre);
                page.MarginBottom(_bottomMarginCm, Unit.Centimetre);
                page.MarginHorizontal(1.8f, Unit.Centimetre);
                page.ContentFromLeftToRight();
                page.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(9f).FontColor("#1A1A1A"));

                // Body-only: NO generated Header and NO generated Footer
                page.Content().Element(ComposeContent);
            });
        }

        private void ComposeContent(IContainer container)
        {
            container.Column(col =>
            {
                for (int i = 0; i < _selectedTests.Count; i++)
                {
                    var test = _selectedTests[i];
                    int sectionNumber = i + 1;

                    if (i > 0)
                    {
                        col.Item().PaddingTop(14);
                    }

                    col.Item().Element(c => ComposeTestSection(c, test, sectionNumber));
                }
            });
        }

        private void ComposeTestSection(IContainer container, ConsolidatedTestDto test, int sectionNumber)
        {
            string testTitle = GetExactOrEnglishTestTitle(test.TestName);

            container.Column(col =>
            {
                // Test Section Title Bar
                col.Item().ShowEntire().Background("#172B4D").PaddingVertical(4.5f).PaddingHorizontal(10).Row(row =>
                {
                    row.RelativeItem().Text($"{sectionNumber}. {testTitle}")
                        .FontFamily("Arial").Bold().FontSize(10.5f).FontColor(Colors.White);

                    if (!string.IsNullOrWhiteSpace(test.CategoryName) && !ParameterValidationHelper.ContainsArabic(test.CategoryName))
                    {
                        row.AutoItem().AlignMiddle().Text(test.CategoryName)
                            .FontFamily("Arial").FontSize(8f).FontColor("#CBD5E1");
                    }
                });

                var parameters = test.Parameters ?? new List<ParameterResultEntryDto>();

                if (parameters.Count == 0)
                {
                    col.Item().Border(0.5f).BorderColor("#CBD5E1").Background("#F8FAFC").Padding(8)
                        .AlignCenter().Text("No parameters recorded for this test.")
                        .FontFamily("Arial").Italic().FontSize(8.5f).FontColor("#64748B");
                    return;
                }

                // Parameter Table (with repeating header on page break and non-splitting rows)
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(3.2f); // Parameter
                        columns.RelativeColumn(1.8f); // Result
                        columns.RelativeColumn(1.5f); // Unit
                        columns.RelativeColumn(2.5f); // Reference Range
                    });

                    table.Header(header =>
                    {
                        static IContainer HeaderCell(IContainer c) =>
                            c.Border(0.5f).BorderColor("#CBD5E1").Background("#334155").PaddingVertical(4).PaddingHorizontal(6);

                        header.Cell().Element(HeaderCell).AlignLeft().Text("Parameter").Bold().FontSize(8.5f).FontColor(Colors.White);
                        header.Cell().Element(HeaderCell).AlignCenter().Text("Result").Bold().FontSize(8.5f).FontColor(Colors.White);
                        header.Cell().Element(HeaderCell).AlignCenter().Text("Unit").Bold().FontSize(8.5f).FontColor(Colors.White);
                        header.Cell().Element(HeaderCell).AlignCenter().Text("Reference Range").Bold().FontSize(8.5f).FontColor(Colors.White);
                    });

                    for (int rowIdx = 0; rowIdx < parameters.Count; rowIdx++)
                    {
                        var p = parameters[rowIdx];
                        string bgColor = (rowIdx % 2 == 0) ? "#FFFFFF" : "#F8FAFC";

                        string paramName = GetExactOrEnglishParamName(p.ParameterName);
                        string resultVal = GetExactOrEnglishResult(p.ResultValue);
                        string unitVal = GetExactOrEnglishUnit(p.Unit);
                        string refRange = GetExactOrEnglishReferenceRange(p.FormattedNormalRange, p.NormalText);

                        bool isAbnormal = p.Flag == AbnormalFlagEnum.High || p.Flag == AbnormalFlagEnum.Low || p.Flag == AbnormalFlagEnum.Abnormal;
                        bool isCustomBold = p.IsBold || (p.Notes != null && p.Notes.Contains("bold=1"));
                        string? customColor = !string.IsNullOrWhiteSpace(p.TextColor) ? p.TextColor : null;
                        string fontColor = !string.IsNullOrEmpty(customColor) ? customColor : (isAbnormal ? Colors.Red.Darken2 : "#0F172A");

                        IContainer RowCell(IContainer c) =>
                            c.ShowEntire().Border(0.5f).BorderColor("#E2E8F0").Background(bgColor).PaddingVertical(3.5f).PaddingHorizontal(6);

                        table.Cell().Element(RowCell).AlignLeft().Text(paramName).Bold().FontSize(8.5f).FontColor("#1E293B");

                        var resText = table.Cell().Element(RowCell).AlignCenter().Text(resultVal).FontSize(9f).FontColor(fontColor);
                        if (isAbnormal || isCustomBold)
                            resText.Bold();

                        table.Cell().Element(RowCell).AlignCenter().Text(unitVal).FontSize(8.5f).FontColor("#475569");
                        table.Cell().Element(RowCell).AlignCenter().Text(refRange).FontSize(8.5f).FontColor("#475569");
                    }
                });
            });
        }

        private static string GetExactOrEnglishTestTitle(string testName)
        {
            if (string.IsNullOrWhiteSpace(testName)) return "LABORATORY TEST";
            string trimmed = testName.Trim();
            if (!ParameterValidationHelper.ContainsArabic(trimmed))
                return trimmed;

            return LabReportEnglishHelper.NormalizeTestName(trimmed);
        }

        private static string GetExactOrEnglishParamName(string paramName)
        {
            if (string.IsNullOrWhiteSpace(paramName)) return "";
            string trimmed = paramName.Trim();
            if (!ParameterValidationHelper.ContainsArabic(trimmed))
                return trimmed;

            return LabReportEnglishHelper.NormalizeParameterName(trimmed);
        }

        private static string GetExactOrEnglishResult(string? resultValue)
        {
            if (string.IsNullOrWhiteSpace(resultValue)) return "-";
            string trimmed = resultValue.Trim();
            if (!ParameterValidationHelper.ContainsArabic(trimmed))
                return trimmed;

            return LabReportEnglishHelper.NormalizeResultValue(trimmed);
        }

        private static string GetExactOrEnglishUnit(string? unit)
        {
            if (string.IsNullOrWhiteSpace(unit)) return "";
            string trimmed = unit.Trim();
            if (!ParameterValidationHelper.ContainsArabic(trimmed))
                return trimmed;

            return LabReportEnglishHelper.NormalizeUnit(trimmed);
        }

        private static string GetExactOrEnglishReferenceRange(string? formattedNormalRange, string? normalText)
        {
            string raw = !string.IsNullOrWhiteSpace(formattedNormalRange)
                ? formattedNormalRange.Trim()
                : (normalText ?? "").Trim();

            if (string.IsNullOrWhiteSpace(raw)) return "-";
            if (!ParameterValidationHelper.ContainsArabic(raw))
                return raw;

            return LabReportEnglishHelper.NormalizeNormalRange(formattedNormalRange ?? "", normalText);
        }
    }
}
