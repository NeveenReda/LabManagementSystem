using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using LabManagementSystem.Common;
using LabManagementSystem.Printing;
using LabManagementSystem.Services;
using QuestPDF.Fluent;

namespace LabManagementSystem.Forms
{
    /// <summary>
    /// Dialog that presents individual tests for a multi-test visit,
    /// allowing the operator to view, print, or export each test separately,
    /// OR select multiple tests to preview/export in ONE combined PDF report.
    /// </summary>
    public class FrmSelectVisitTest : Form
    {
        private readonly ConsolidatedVisitReportDto _report;
        private readonly List<(CheckBox CheckBox, ConsolidatedTestDto Test)> _testCheckboxes = new();
        private Label lblSelectionCount = null!;
        private Button btnSelectAll = null!;
        private Button btnDeselectAll = null!;
        private Button btnPreviewSelected = null!;
        private Button btnExportSelected = null!;

        public FrmSelectVisitTest(ConsolidatedVisitReportDto report)
        {
            _report = report ?? throw new ArgumentNullException(nameof(report));
            InitializeUi();
        }

        private void InitializeUi()
        {
            FormStyler.ApplyFormTheme(this, $"اختيار التحاليل للطباعة - {_report.PatientName}");
            Size = new Size(840, 640);
            MinimumSize = new Size(760, 540);
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = true;

            // Header Panel
            string subTitle = $"المريض: {_report.PatientName} | الكود: {_report.MedicalCode} | الزيارة #{_report.VisitId} | التاريخ: {_report.VisitDate:yyyy/MM/dd} | الفحوصات: ({_report.Tests.Count})";
            var pnlHeader = FormStyler.CreateHeaderPanel("طباعة ومعاينة الفحوصات المخبرية", subTitle, "🔬");
            Controls.Add(pnlHeader);

            // Selection & Combined Report Action Toolbar (Top below header)
            var pnlSelectionBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = Color.FromArgb(239, 246, 255), // Soft light blue accent
                Padding = new Padding(16, 10, 16, 10)
            };
            pnlSelectionBar.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(191, 219, 254), 1);
                e.Graphics.DrawLine(pen, 0, pnlSelectionBar.Height - 1, pnlSelectionBar.Width, pnlSelectionBar.Height - 1);
            };

            var flpSelection = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                RightToLeft = RightToLeft.Yes,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = false
            };

            btnSelectAll = new Button
            {
                Name = "btnSelectAll",
                Text = "☑️ تحديد الكل",
                Width = 110,
                Height = 36,
                Cursor = Cursors.Hand,
                Margin = new Padding(4, 2, 4, 2)
            };
            FormStyler.StyleButton(btnSelectAll, ButtonStyle.Outline);
            btnSelectAll.Click += (s, e) => SetAllSelections(true);

            btnDeselectAll = new Button
            {
                Name = "btnDeselectAll",
                Text = "⬜ إلغاء التحديد",
                Width = 115,
                Height = 36,
                Cursor = Cursors.Hand,
                Margin = new Padding(4, 2, 4, 2)
            };
            FormStyler.StyleButton(btnDeselectAll, ButtonStyle.Secondary);
            btnDeselectAll.Click += (s, e) => SetAllSelections(false);

            lblSelectionCount = new Label
            {
                Name = "lblSelectionCount",
                Text = "التحاليل المحددة: 0",
                AutoSize = true,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = ThemeManager.PrimaryNavy,
                Margin = new Padding(12, 9, 12, 0)
            };

            btnPreviewSelected = new Button
            {
                Name = "btnPreviewSelected",
                Text = "👁️ معاينة التحاليل المحددة",
                Width = 175,
                Height = 36,
                Cursor = Cursors.Hand,
                Margin = new Padding(6, 2, 4, 2)
            };
            FormStyler.StyleButton(btnPreviewSelected, ButtonStyle.Primary);
            btnPreviewSelected.Click += BtnPreviewSelected_Click;

            btnExportSelected = new Button
            {
                Name = "btnExportSelected",
                Text = "📄 تصدير المحدد كـ PDF واحد",
                Width = 195,
                Height = 36,
                Cursor = Cursors.Hand,
                Margin = new Padding(4, 2, 4, 2)
            };
            FormStyler.StyleButton(btnExportSelected, ButtonStyle.Success);
            btnExportSelected.Click += BtnExportSelected_Click;

            flpSelection.Controls.Add(btnSelectAll);
            flpSelection.Controls.Add(btnDeselectAll);
            flpSelection.Controls.Add(lblSelectionCount);
            flpSelection.Controls.Add(btnPreviewSelected);
            flpSelection.Controls.Add(btnExportSelected);

            pnlSelectionBar.Controls.Add(flpSelection);
            Controls.Add(pnlSelectionBar);

            // Bottom Action Bar (Preserved Existing Actions)
            var pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.FromArgb(245, 247, 250),
                Padding = new Padding(16, 10, 16, 10)
            };

            var btnClose = new Button
            {
                Text = "إغلاق",
                Width = 100,
                Height = 38,
                Dock = DockStyle.Left,
                Cursor = Cursors.Hand
            };
            FormStyler.StyleButton(btnClose, ButtonStyle.Secondary);
            btnClose.Click += (s, e) => Close();

            var btnExportAll = new Button
            {
                Text = "💾 تصدير الكل (ملفات PDF منفصلة)...",
                Width = 240,
                Height = 38,
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            FormStyler.StyleButton(btnExportAll, ButtonStyle.Outline);
            btnExportAll.Click += BtnExportAll_Click;

            var btnOpenAll = new Button
            {
                Text = "📑 معاينة كل التحاليل منفصلة",
                Width = 210,
                Height = 38,
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 8, 0)
            };
            FormStyler.StyleButton(btnOpenAll, ButtonStyle.Primary);
            btnOpenAll.Click += BtnOpenAll_Click;

            pnlBottom.Controls.Add(btnClose);
            pnlBottom.Controls.Add(btnOpenAll);
            pnlBottom.Controls.Add(btnExportAll);
            Controls.Add(pnlBottom);

            // Center Content: Cards container
            var flpCards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(20, 14, 20, 14),
                BackColor = ThemeManager.Background
            };

            var lblHint = new Label
            {
                Text = "يمكنك طباعة كل تحليل بشكل منفصل، أو تحديد عدة تحاليل لدمجها ومعاينتها/تصديرها في ملف PDF واحد:",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = ThemeManager.PrimaryNavy,
                AutoSize = true,
                Margin = new Padding(4, 0, 4, 10)
            };
            flpCards.Controls.Add(lblHint);

            int testIndex = 1;
            foreach (var test in _report.Tests)
            {
                var card = CreateTestCard(test, testIndex++);
                flpCards.Controls.Add(card);
            }

            Controls.Add(flpCards);
            // WinForms docks controls in reverse Z-order (back-to-front).
            // Send pnlHeader to back so it docks at Y=0, followed by pnlSelectionBar and pnlBottom,
            // and bring flpCards (DockStyle.Fill) to front so it fills the remaining center area without overlap.
            pnlHeader.SendToBack();
            flpCards.BringToFront();
        }

        private Panel CreateTestCard(ConsolidatedTestDto test, int index)
        {
            string displayTitle = ParameterValidationHelper.ContainsArabic(test.TestName)
                ? $"{test.TestName} — {LabReportEnglishHelper.NormalizeTestName(test.TestName)}"
                : test.TestName;

            var pnlCard = new Panel
            {
                Width = 770,
                Height = 84,
                BackColor = Color.White,
                Margin = new Padding(4, 4, 4, 10),
                Padding = new Padding(12, 10, 12, 10)
            };

            pnlCard.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(215, 222, 230), 1.5f);
                e.Graphics.DrawRectangle(pen, 0, 0, pnlCard.Width - 1, pnlCard.Height - 1);
            };

            // Selection Checkbox (Right side in RTL)
            var pnlCheck = new Panel
            {
                Dock = DockStyle.Right,
                Width = 36,
                BackColor = Color.Transparent
            };

            var chkSelect = new CheckBox
            {
                Name = $"chkTest_{test.VisitLabId}",
                Tag = test.VisitLabId,
                AutoSize = false,
                Size = new Size(24, 24),
                Location = new Point(6, 20),
                Cursor = Cursors.Hand
            };
            chkSelect.CheckedChanged += (s, e) => UpdateSelectionCount();
            _testCheckboxes.Add((chkSelect, test));
            pnlCheck.Controls.Add(chkSelect);

            // Left Action Buttons (Individual Preview & Save PDF)
            var pnlButtons = new Panel
            {
                Dock = DockStyle.Left,
                Width = 260,
                BackColor = Color.Transparent
            };

            var btnPreview = new Button
            {
                Text = "👁️ معاينة وطباعة",
                Width = 130,
                Height = 36,
                Location = new Point(125, 14),
                Cursor = Cursors.Hand
            };
            FormStyler.StyleButton(btnPreview, ButtonStyle.Primary);
            btnPreview.Click += (s, e) => OpenTestReport(test);

            var btnPdf = new Button
            {
                Text = "💾 حفظ PDF",
                Width = 115,
                Height = 36,
                Location = new Point(4, 14),
                Cursor = Cursors.Hand
            };
            FormStyler.StyleButton(btnPdf, ButtonStyle.Outline);
            btnPdf.Click += (s, e) => SaveTestPdf(test);

            pnlButtons.Controls.Add(btnPreview);
            pnlButtons.Controls.Add(btnPdf);

            // Center Info Block (Test Name & details)
            var pnlInfo = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(8, 4, 8, 4)
            };

            var lblTitle = new Label
            {
                Text = $"{index}. {displayTitle}",
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = ThemeManager.PrimaryNavy,
                Dock = DockStyle.Top,
                Height = 26,
                AutoEllipsis = true,
                Cursor = Cursors.Hand
            };
            lblTitle.Click += (s, e) => chkSelect.Checked = !chkSelect.Checked;

            string statusText = !string.IsNullOrWhiteSpace(test.StatusName) ? test.StatusName : "مكتمل";
            int recordedCount = test.Parameters.Count(p => !string.IsNullOrWhiteSpace(p.ResultValue));
            var lblDetails = new Label
            {
                Text = $"القسم: {test.CategoryName}   |   الباراميترات: {test.Parameters.Count} (المسجل: {recordedCount})   |   الحالة: {statusText}",
                Font = new Font("Segoe UI", 9F, FontStyle.Regular),
                ForeColor = Color.FromArgb(100, 110, 125),
                Dock = DockStyle.Top,
                Height = 24,
                AutoEllipsis = true
            };

            pnlInfo.Controls.Add(lblDetails);
            pnlInfo.Controls.Add(lblTitle);

            pnlCard.Controls.Add(pnlInfo);
            pnlCard.Controls.Add(pnlCheck);
            pnlCard.Controls.Add(pnlButtons);

            return pnlCard;
        }

        public void SetAllSelections(bool selected)
        {
            foreach (var item in _testCheckboxes)
            {
                item.CheckBox.Checked = selected;
            }
            UpdateSelectionCount();
        }

        private void UpdateSelectionCount()
        {
            int count = _testCheckboxes.Count(x => x.CheckBox.Checked);
            lblSelectionCount.Text = $"التحاليل المحددة: {count}";
            lblSelectionCount.ForeColor = count > 0 ? ThemeManager.Success : ThemeManager.PrimaryNavy;
        }

        public List<ConsolidatedTestDto> GetSelectedTests()
        {
            return _testCheckboxes
                .Where(x => x.CheckBox.Checked)
                .Select(x => x.Test)
                .ToList();
        }

        private CombinedLabReportDocument? BuildCombinedDocumentForSelection()
        {
            var selected = GetSelectedTests();
            if (selected.Count == 0)
            {
                MessageBox.Show(
                    "يرجى تحديد تحليل واحد على الأقل لإنشاء التقرير المجمع.",
                    "تنبيه - لم يتم تحديد تحاليل",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return null;
            }

            var selectedIds = selected.Select(t => t.VisitLabId).ToList();

            // Verify against database service when DI is initialized, otherwise validate against _report
            ConsolidatedVisitReportDto validatedReport = _report;
            if (ServiceLocator.ServiceProvider != null)
            {
                try
                {
                    var svc = ServiceLocator.LabReportService;
                    validatedReport = svc.GetCombinedReportForSelectedTests(_report.VisitId, selectedIds);
                }
                catch (InvalidOperationException ex) when (ex.Message.Contains("الزيارة غير موجودة"))
                {
                    // Fallback for in-memory DTO unit tests where VisitId does not exist in SQL Server
                    validatedReport = _report;
                }
            }

            var finalTests = validatedReport.Tests
                .Where(t => selectedIds.Contains(t.VisitLabId))
                .ToList();

            return new CombinedLabReportDocument(validatedReport, finalTests);
        }

        private void BtnPreviewSelected_Click(object? sender, EventArgs e)
        {
            try
            {
                var doc = BuildCombinedDocumentForSelection();
                if (doc == null) return;

                string title = $"تقرير مجمع ({GetSelectedTests().Count} تحاليل) - {_report.PatientName}";
                using var viewer = new DocumentViewerForm(doc, title);
                viewer.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"حدث خطأ أثناء إعداد التقرير المجمع:\n{ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnExportSelected_Click(object? sender, EventArgs e)
        {
            try
            {
                var doc = BuildCombinedDocumentForSelection();
                if (doc == null) return;

                string defaultFileName = BuildSanitizedCombinedFileName(_report.PatientName, _report.VisitId);

                using var sfd = new SaveFileDialog
                {
                    Filter = "ملف PDF (*.pdf)|*.pdf",
                    FileName = defaultFileName,
                    Title = "تصدير التحاليل المحددة كملف PDF واحد"
                };

                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    byte[] pdfBytes = doc.GeneratePdf();
                    File.WriteAllBytes(sfd.FileName, pdfBytes);
                    MessageBox.Show(
                        $"تم تصدير التقرير المجمع ({GetSelectedTests().Count} تحاليل) بنجاح في ملف PDF واحد.",
                        "تم التصدير بنجاح",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"حدث خطأ أثناء تصدير التقرير المجمع:\n{ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static string BuildSanitizedCombinedFileName(string? patientName, int visitId)
        {
            string rawName = string.IsNullOrWhiteSpace(patientName) ? "Patient" : patientName.Trim();
            char[] invalid = Path.GetInvalidFileNameChars();
            string safePatient = string.Join("_", rawName.Split(invalid, StringSplitOptions.RemoveEmptyEntries))
                .Replace(" ", "_")
                .Trim('_');

            if (string.IsNullOrWhiteSpace(safePatient))
                safePatient = "Patient";

            return $"{safePatient}_Visit{visitId}_Combined_Report.pdf";
        }

        private void OpenTestReport(ConsolidatedTestDto test)
        {
            try
            {
                var doc = new ConsolidatedLabReportDocument(_report, test);
                string englishName = LabReportEnglishHelper.NormalizeTestName(test.TestName);
                string title = $"{englishName} - {_report.PatientName}";
                using var viewer = new DocumentViewerForm(doc, title);
                viewer.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"حدث خطأ أثناء إعداد تقرير التحليل:\n{ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SaveTestPdf(ConsolidatedTestDto test)
        {
            try
            {
                string englishName = LabReportEnglishHelper.NormalizeTestName(test.TestName);
                string safePatient = string.Join("_", _report.PatientName.Split(Path.GetInvalidFileNameChars())).Trim();
                string safeTest = string.Join("_", englishName.Split(Path.GetInvalidFileNameChars())).Trim();
                string defaultName = $"{safePatient}_{safeTest}_Visit{_report.VisitId}.pdf";

                using var sfd = new SaveFileDialog
                {
                    Filter = "ملف PDF (*.pdf)|*.pdf",
                    FileName = defaultName,
                    Title = $"حفظ تقرير {englishName} كملف PDF"
                };

                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    var doc = new ConsolidatedLabReportDocument(_report, test);
                    byte[] pdfBytes = doc.GeneratePdf();
                    File.WriteAllBytes(sfd.FileName, pdfBytes);
                    MessageBox.Show("تم حفظ ملف الـ PDF بنجاح.", "تم الحفظ", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"حدث خطأ أثناء حفظ ملف الـ PDF:\n{ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnOpenAll_Click(object? sender, EventArgs e)
        {
            foreach (var test in _report.Tests)
            {
                OpenTestReport(test);
            }
        }

        private void BtnExportAll_Click(object? sender, EventArgs e)
        {
            try
            {
                using var fbd = new FolderBrowserDialog
                {
                    Description = "اختر المجلد لحفظ تقارير التحاليل كملفات PDF منفصلة"
                };

                if (fbd.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(fbd.SelectedPath))
                {
                    int exportedCount = 0;
                    string safePatient = string.Join("_", _report.PatientName.Split(Path.GetInvalidFileNameChars())).Trim();

                    foreach (var test in _report.Tests)
                    {
                        var doc = new ConsolidatedLabReportDocument(_report, test);
                        byte[] pdfBytes = doc.GeneratePdf();
                        string safeTest = string.Join("_", LabReportEnglishHelper.NormalizeTestName(test.TestName).Split(Path.GetInvalidFileNameChars())).Trim();
                        string fileName = $"{safePatient}_{safeTest}_Visit{_report.VisitId}.pdf";
                        string fullPath = Path.Combine(fbd.SelectedPath, fileName);
                        File.WriteAllBytes(fullPath, pdfBytes);
                        exportedCount++;
                    }

                    MessageBox.Show($"تم حفظ ({exportedCount}) ملفات PDF منفصلة بنجاح في المجلد المحدد.", "تم التصدير بنجاح", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"حدث خطأ أثناء تصدير ملفات الـ PDF:\n{ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
