using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using LabManagementSystem.Common;
using LabManagementSystem.Enums;
using LabManagementSystem.Forms;
using LabManagementSystem.Models;
using LabManagementSystem.Printing;
using LabManagementSystem.Services;
using Microsoft.Extensions.DependencyInjection;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using Xunit;

namespace LabManagementSystem.Tests
{
    public class CombinedReportAndEnglishParametersTests
    {
        private readonly Func<LabContext> _contextFactory = () => new LabContext();
        private readonly ILabSettingsService _settingsService;
        private readonly ILabReportService _reportService;
        private readonly IVisitService _visitService;

        public CombinedReportAndEnglishParametersTests()
        {
            QuestPDF.Settings.License = LicenseType.Community;

            var services = new ServiceCollection();
            services.AddTransient<LabContext>();
            services.AddSingleton<Func<LabContext>>(sp => () => sp.GetRequiredService<LabContext>());
            services.AddSingleton<ILabSettingsService, LabSettingsService>();
            services.AddSingleton<ILabReportService, LabReportService>();
            services.AddSingleton<IVisitService, VisitService>();
            services.AddSingleton<IPatientService, PatientService>();
            services.AddSingleton<IDoctorService, DoctorService>();
            services.AddSingleton<ILookupCacheService, LookupCacheService>();

            ServiceLocator.Initialize(services.BuildServiceProvider());

            _settingsService = new LabSettingsService(_contextFactory);
            _reportService = new LabReportService(_contextFactory);
            _visitService = new VisitService(_contextFactory);
        }

        [Fact]
        public void Test1_And_Test3_SelectTwoTests_SelectionControls_And_CombinedPdf_ShouldWork() => StaTestRunner.Run(() =>
        {
            var tests = new List<ConsolidatedTestDto>
            {
                new()
                {
                    VisitLabId = 1001, LabId = 1, TestName = "Complete Blood Count", CategoryName = "Hematology",
                    Parameters = new List<ParameterResultEntryDto>
                    {
                        new() { ParameterName = "Hemoglobin", ResultValue = "14.2", Unit = "g/dL", FormattedNormalRange = "13.5 - 17.5" },
                        new() { ParameterName = "Platelets", ResultValue = "250", Unit = "10³/µL", FormattedNormalRange = "150 - 450" }
                    }
                },
                new()
                {
                    VisitLabId = 1002, LabId = 2, TestName = "Urine Analysis", CategoryName = "Microscopy",
                    Parameters = new List<ParameterResultEntryDto>
                    {
                        new() { ParameterName = "Color", ResultValue = "Yellow", FormattedNormalRange = "Yellow" }
                    }
                },
                new()
                {
                    VisitLabId = 1003, LabId = 3, TestName = "Thyroid Profile", CategoryName = "Hormones",
                    Parameters = new List<ParameterResultEntryDto>
                    {
                        new() { ParameterName = "TSH", ResultValue = "2.1", Unit = "µIU/mL", FormattedNormalRange = "0.4 - 4.0" },
                        new() { ParameterName = "Free T3", ResultValue = "3.2", Unit = "pg/mL", FormattedNormalRange = "2.3 - 4.2" }
                    }
                },
                new()
                {
                    VisitLabId = 1004, LabId = 4, TestName = "Liver Function Test", CategoryName = "Chemistry",
                    Parameters = new List<ParameterResultEntryDto>
                    {
                        new() { ParameterName = "ALT", ResultValue = "22", Unit = "U/L", FormattedNormalRange = "7 - 56" }
                    }
                }
            };

            var report = new ConsolidatedVisitReportDto
            {
                VisitId = 777,
                PatientId = 10,
                VisitDate = DateTime.Today,
                PatientName = "John Doe",
                MedicalCode = "PAT-777",
                Age = 32,
                Gender = "Male",
                Tests = tests
            };

            using var frm = new FrmSelectVisitTest(report);
            var lblCount = frm.Controls.Find("lblSelectionCount", true).OfType<Label>().FirstOrDefault();
            Assert.NotNull(lblCount);
            Assert.Equal("التحاليل المحددة: 0", lblCount.Text);

            // Select All -> 4
            frm.SetAllSelections(true);
            Assert.Equal(4, frm.GetSelectedTests().Count);
            Assert.Equal("التحاليل المحددة: 4", lblCount.Text);

            // Deselect All -> 0
            frm.SetAllSelections(false);
            Assert.Empty(frm.GetSelectedTests());
            Assert.Equal("التحاليل المحددة: 0", lblCount.Text);

            // Select two non-consecutive tests: CBC (1001) and Thyroid Profile (1003)
            var chk1 = frm.Controls.Find("chkTest_1001", true).OfType<CheckBox>().First();
            var chk3 = frm.Controls.Find("chkTest_1003", true).OfType<CheckBox>().First();
            chk1.Checked = true;
            chk3.Checked = true;

            var selected = frm.GetSelectedTests();
            Assert.Equal(2, selected.Count);
            Assert.Equal("التحاليل المحددة: 2", lblCount.Text);

            // Generate ONE combined PDF
            var combinedDoc = new CombinedLabReportDocument(report, selected);
            byte[] pdfBytes = combinedDoc.GeneratePdf();
            Assert.NotNull(pdfBytes);
            Assert.True(pdfBytes.Length > 1500);
            Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

            // Empty selection must throw in CombinedLabReportDocument
            Assert.Throws<InvalidOperationException>(() => new CombinedLabReportDocument(report, new List<ConsolidatedTestDto>()));

            // Cross-visit/invalid test ID must throw
            var foreignTest = new ConsolidatedTestDto { VisitLabId = 99999, TestName = "Foreign" };
            Assert.Throws<InvalidOperationException>(() => new CombinedLabReportDocument(report, new[] { foreignTest }));
        });

        [Fact]
        public void Test2_FilenameSanitization_ShouldProduceSafeCombinedReportName()
        {
            string fileName = FrmSelectVisitTest.BuildSanitizedCombinedFileName("أحمد / محمد : علي*", 452);
            Assert.EndsWith("_Visit452_Combined_Report.pdf", fileName);
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                Assert.DoesNotContain(c, fileName);
            }
        }

        [Fact]
        public void Test4_MultiPageCombinedPdf_WithManyParameters_ShouldGenerateMultiplePagesCleanly()
        {
            var manyParams1 = Enumerable.Range(1, 35)
                .Select(i => new ParameterResultEntryDto
                {
                    ParameterName = $"Biochemistry Marker {i}",
                    ResultValue = $"{10 + i}.5",
                    Unit = "mg/dL",
                    FormattedNormalRange = "5.0 - 50.0"
                }).ToList();

            var manyParams2 = Enumerable.Range(1, 30)
                .Select(i => new ParameterResultEntryDto
                {
                    ParameterName = $"Immunology Marker {i}",
                    ResultValue = i % 2 == 0 ? "Negative" : "Positive",
                    Unit = "µIU/mL",
                    FormattedNormalRange = "Negative"
                }).ToList();

            var report = new ConsolidatedVisitReportDto
            {
                VisitId = 888,
                PatientId = 20,
                VisitDate = DateTime.Today,
                PatientName = "MultiPage Patient",
                MedicalCode = "MP-888",
                Age = 45,
                Gender = "Female",
                Tests = new List<ConsolidatedTestDto>
                {
                    new() { VisitLabId = 1, TestName = "Comprehensive Metabolic Panel", Parameters = manyParams1 },
                    new() { VisitLabId = 2, TestName = "Autoimmune Panel", Parameters = manyParams2 }
                }
            };

            var doc = new CombinedLabReportDocument(report, report.Tests);
            byte[] pdfBytes = doc.GeneratePdf();
            var images = doc.GenerateImages().ToList();

            Assert.True(pdfBytes.Length > 3000);
            Assert.True(images.Count >= 2, $"Expected multi-page combined PDF (>=2 pages), got {images.Count}");
        }

        [Fact]
        public void Test5_And_Test6_EnglishOnlyParameterValidation_And_UiHeaders_ShouldWork() => StaTestRunner.Run(() =>
        {
            // 1. UI validation checks
            var valid1 = FrmLabParametersDialog.ValidateParameterInput("Hemoglobin", true, "13.5", "17.5", null, "g/dL");
            Assert.True(valid1.IsValid);

            var validScientific = FrmLabParametersDialog.ValidateParameterInput("TSH", false, null, null, "< 4.0", "µIU/mL");
            Assert.True(validScientific.IsValid);

            var validUnitSymbols = FrmLabParametersDialog.ValidateParameterInput("White Blood Cells", true, "4.0", "11.0", null, "10³/µL");
            Assert.True(validUnitSymbols.IsValid);

            // Arabic parameter name rejected
            var arabicName = FrmLabParametersDialog.ValidateParameterInput("هيموجلوبين", true, "12", "16", null, "g/dL");
            Assert.False(arabicName.IsValid);

            // Arabic unit rejected
            var arabicUnit = FrmLabParametersDialog.ValidateParameterInput("Hemoglobin", true, "12", "16", null, "جم/ديسيلتر");
            Assert.False(arabicUnit.IsValid);

            // Arabic textual reference range rejected
            var arabicNormalText = FrmLabParametersDialog.ValidateParameterInput("Glucose", false, null, null, "سلبي", "mg/dL");
            Assert.False(arabicNormalText.IsValid);

            // 2. Service-level persistence & validation against database
            Lab? tempLab = null;
            try
            {
                using (var db = _contextFactory())
                {
                    var cat = db.LabCategorys.First();
                    tempLab = new Lab
                    {
                        Name = $"__ENG_PARAM_TEST_{Guid.NewGuid():N}"[..28],
                        Price = 100m,
                        Days = 1,
                        LabCategoryId = cat.Id
                    };
                    db.Labs.Add(tempLab);
                    db.SaveChanges();
                }

                // Service-level must reject Arabic parameter name
                Assert.Throws<InvalidOperationException>(() => _settingsService.SaveParameter(new LabParameter
                {
                    LabId = tempLab.Id,
                    Name = "سكر صائم",
                    Unit = "mg/dL",
                    IsNumeric = true,
                    NormalRangeMin = 70,
                    NormalRangeMax = 100
                }));

                // Service-level must reject Arabic unit
                Assert.Throws<InvalidOperationException>(() => _settingsService.SaveParameter(new LabParameter
                {
                    LabId = tempLab.Id,
                    Name = "Fasting Glucose",
                    Unit = "مجم",
                    IsNumeric = true,
                    NormalRangeMin = 70,
                    NormalRangeMax = 100
                }));

                // Valid English parameter saves and trims whitespace
                _settingsService.SaveParameter(new LabParameter
                {
                    LabId = tempLab.Id,
                    Name = "  Free T4  ",
                    Unit = "  pg/mL  ",
                    IsNumeric = true,
                    NormalRangeMin = 0.8m,
                    NormalRangeMax = 1.8m,
                    DisplayOrder = 1
                });

                var savedParams = _settingsService.GetParametersForLab(tempLab.Id);
                Assert.Single(savedParams);
                Assert.Equal("Free T4", savedParams[0].Name);
                Assert.Equal("pg/mL", savedParams[0].Unit);

                // Duplicate case-insensitive parameter name in same test must be rejected
                Assert.Throws<InvalidOperationException>(() => _settingsService.SaveParameter(new LabParameter
                {
                    LabId = tempLab.Id,
                    Name = "free t4",
                    Unit = "pg/mL",
                    IsNumeric = true,
                    NormalRangeMin = 0.8m,
                    NormalRangeMax = 1.8m
                }));

                // Verify FrmLabParametersDialog has English headers
                using var dlg = new FrmLabParametersDialog(tempLab.Id, tempLab.Name);
                var dgv = dlg.Controls.Find("dgvParams", true).OfType<DataGridView>().FirstOrDefault()
                    ?? FindControlRecursive<DataGridView>(dlg);
                Assert.NotNull(dgv);
                Assert.Equal("Parameter Name", dgv.Columns["colName"]!.HeaderText);
                Assert.Equal("Unit", dgv.Columns["colUnit"]!.HeaderText);
                Assert.Equal("Result Type", dgv.Columns["colResultType"]!.HeaderText);
                Assert.Equal("Reference Range", dgv.Columns["colNormalText"]!.HeaderText);
            }
            finally
            {
                if (tempLab != null)
                {
                    using var db = _contextFactory();
                    var pList = db.LabParameters.Where(p => p.LabId == tempLab.Id).ToList();
                    db.LabParameters.RemoveRange(pList);
                    var cats = db.LabParameterCategories.Where(c => c.LabId == tempLab.Id).ToList();
                    db.LabParameterCategories.RemoveRange(cats);
                    var labEntity = db.Labs.Find(tempLab.Id);
                    if (labEntity != null) db.Labs.Remove(labEntity);
                    db.SaveChanges();
                }
            }
        });

        [Fact]
        public async Task Test7_DatabaseIntegrity_And_CombinedReportService_ShouldReturnExactSelectedTestsOnly()
        {
            Patient? patient = null;
            Lab? lab1 = null;
            Lab? lab2 = null;
            Lab? lab3 = null;
            int visitId = 0;

            try
            {
                using (var db = _contextFactory())
                {
                    var cat = db.LabCategorys.First();
                    var gender = db.Genders.First();

                    lab1 = new Lab { Name = $"__COMB_L1_{Guid.NewGuid():N}"[..24], Price = 100m, Days = 1, LabCategoryId = cat.Id };
                    lab2 = new Lab { Name = $"__COMB_L2_{Guid.NewGuid():N}"[..24], Price = 150m, Days = 1, LabCategoryId = cat.Id };
                    lab3 = new Lab { Name = $"__COMB_L3_{Guid.NewGuid():N}"[..24], Price = 200m, Days = 1, LabCategoryId = cat.Id };
                    db.Labs.AddRange(lab1, lab2, lab3);

                    patient = new Patient
                    {
                        Name = "Combined Integrity Patient",
                        MedicalCode = $"CI{DateTime.Now:MMddHHmmss}",
                        Phone = "01000000000",
                        AgeAtRecord = 28,
                        GenderId = gender.Id
                    };
                    db.Patients.Add(patient);
                    db.SaveChanges();

                    _settingsService.SaveParameter(new LabParameter { LabId = lab1.Id, Name = "Creatinine", Unit = "mg/dL", IsNumeric = true, NormalRangeMin = 0.7m, NormalRangeMax = 1.3m, DisplayOrder = 1 });
                    _settingsService.SaveParameter(new LabParameter { LabId = lab2.Id, Name = "TSH", Unit = "µIU/mL", IsNumeric = true, NormalRangeMin = 0.4m, NormalRangeMax = 4.0m, DisplayOrder = 1 });
                    _settingsService.SaveParameter(new LabParameter { LabId = lab3.Id, Name = "Urea", Unit = "mg/dL", IsNumeric = true, NormalRangeMin = 15m, NormalRangeMax = 45m, DisplayOrder = 1 });
                }

                visitId = await _visitService.CreateVisitAsync(
                    new Visit { PatientId = patient.Id, VisitDate = DateTime.Now },
                    new List<int> { lab1.Id, lab2.Id, lab3.Id },
                    450m,
                    (int)PaymentMethodEnum.Cash,
                    null);

                var fullReport = await _reportService.GetConsolidatedReportAsync(visitId);
                Assert.Equal(3, fullReport.Tests.Count);

                // Select only lab1 and lab3 (skip lab2)
                var selectedIds = fullReport.Tests
                    .Where(t => t.LabId == lab1.Id || t.LabId == lab3.Id)
                    .Select(t => t.VisitLabId)
                    .ToList();

                var combinedReport = await _reportService.GetCombinedReportForSelectedTestsAsync(visitId, selectedIds);
                Assert.Equal(visitId, combinedReport.VisitId);
                Assert.Equal(patient.Id, combinedReport.PatientId);
                Assert.Equal(2, combinedReport.Tests.Count);
                Assert.DoesNotContain(combinedReport.Tests, t => t.LabId == lab2.Id);

                // Verify exact DB unit preservation
                Assert.Equal("g/dL", LabReportEnglishHelper.NormalizeUnit("g/dL"));
                Assert.Equal("µIU/mL", LabReportEnglishHelper.NormalizeUnit("µIU/mL"));

                var combinedDoc = new CombinedLabReportDocument(combinedReport, combinedReport.Tests);
                byte[] pdfBytes = combinedDoc.GeneratePdf();
                Assert.True(pdfBytes.Length > 1000);
            }
            finally
            {
                using var db = _contextFactory();
                if (visitId > 0)
                {
                    var payments = db.Payments.Where(p => p.VisitId == visitId).ToList();
                    db.Payments.RemoveRange(payments);
                    var vlabs = db.VisitLabs.Where(vl => vl.VisitId == visitId).ToList();
                    db.VisitLabs.RemoveRange(vlabs);
                    var v = db.Visits.Find(visitId);
                    if (v != null) db.Visits.Remove(v);
                }
                if (patient != null)
                {
                    var p = db.Patients.Find(patient.Id);
                    if (p != null) db.Patients.Remove(p);
                }
                foreach (var l in new[] { lab1, lab2, lab3 }.Where(x => x != null))
                {
                    var ps = db.LabParameters.Where(p => p.LabId == l!.Id).ToList();
                    db.LabParameters.RemoveRange(ps);
                    var cs = db.LabParameterCategories.Where(c => c.LabId == l!.Id).ToList();
                    db.LabParameterCategories.RemoveRange(cs);
                    var le = db.Labs.Find(l!.Id);
                    if (le != null) db.Labs.Remove(le);
                }
                db.SaveChanges();
            }
        }

        [Fact]
        public void Visit127_And_FrmSelectVisitTest_AllTestsVisible_NoHeaderOverlap_ShouldWork() => StaTestRunner.Run(() =>
        {
            var report = _reportService.GetConsolidatedReport(127);
            Assert.Equal("20261206001", report.MedicalCode);
            Assert.Equal(2, report.Tests.Count);
            Assert.Contains(report.Tests, t => t.TestName.Contains("CBC", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(report.Tests, t => t.TestName.Contains("Urine", StringComparison.OrdinalIgnoreCase));

            using var frm = new FrmSelectVisitTest(report);
            frm.StartPosition = FormStartPosition.Manual;
            frm.Location = new System.Drawing.Point(-2000, -2000);
            frm.Show();
            Application.DoEvents();

            var flpCards = FindControlRecursive<FlowLayoutPanel>(frm);
            Assert.NotNull(flpCards);

            // flpCards must be docked below the top header and selection bar (never overlapped at Top == 0)
            Assert.True(flpCards.Top >= 120, $"flpCards.Top ({flpCards.Top}) must be below header+selection bar.");

            var checkboxes = new List<CheckBox>();
            CollectControls(flpCards, checkboxes);
            Assert.Equal(2, checkboxes.Count);

            // Both cards must be positioned cleanly inside flpCards without negative or clipped Top
            foreach (var chk in checkboxes)
            {
                var card = chk.Parent?.Parent;
                Assert.NotNull(card);
                Assert.True(card.Top >= 0, $"Test card Top ({card.Top}) must not be negative.");
                Assert.True(card.Visible);
            }

            // Select All -> both CBC and Urine Analysis selected and combined PDF generates cleanly
            frm.SetAllSelections(true);
            var selected = frm.GetSelectedTests();
            Assert.Equal(2, selected.Count);

            var combinedDoc = new CombinedLabReportDocument(report, selected);
            byte[] combinedBytes = combinedDoc.GeneratePdf();
            Assert.True(combinedBytes.Length > 1000);

            // Individual PDFs also work for both
            foreach (var t in report.Tests)
            {
                var singleDoc = new ConsolidatedLabReportDocument(report, t);
                Assert.True(singleDoc.GeneratePdf().Length > 1000);
            }
        });

        [Fact]
        public void MultiTestScenarios_1_2_5_CompleteAndIncomplete_ShouldDisplayAllAssignedTests() => StaTestRunner.Run(() =>
        {
            foreach (int count in new[] { 1, 2, 5 })
            {
                var tests = Enumerable.Range(1, count).Select(i => new ConsolidatedTestDto
                {
                    VisitLabId = 500 + i,
                    LabId = i,
                    TestName = $"Test {i}",
                    StatusName = i % 2 == 0 ? "Completed" : "Pending",
                    Parameters = i == 1
                        ? new List<ParameterResultEntryDto>() // zero parameters
                        : new List<ParameterResultEntryDto> { new() { ParameterName = $"P{i}", ResultValue = i % 2 == 0 ? "10" : "" } }
                }).ToList();

                var report = new ConsolidatedVisitReportDto
                {
                    VisitId = 900 + count,
                    PatientId = 1,
                    VisitDate = DateTime.Today,
                    PatientName = "Test Patient",
                    MedicalCode = $"CODE-{count}",
                    Tests = tests
                };

                using var frm = new FrmSelectVisitTest(report);
                frm.CreateControl();
                frm.PerformLayout();
                frm.SetAllSelections(true);

                Assert.Equal(count, frm.GetSelectedTests().Count);
            }
        });

        private static void CollectControls<T>(Control root, List<T> results) where T : Control
        {
            foreach (Control c in root.Controls)
            {
                if (c is T match) results.Add(match);
                CollectControls(c, results);
            }
        }

        private static T? FindControlRecursive<T>(Control root) where T : Control
        {
            foreach (Control c in root.Controls)
            {
                if (c is T match) return match;
                var nested = FindControlRecursive<T>(c);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
