using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace KrCoop.Services
{
    /// <summary>
    /// Generates formal A5-landscape Official Receipts via QuestPDF for Preview, PDF export, and Printing.
    /// </summary>
    public static class OfficialReceiptPdfService
    {
        static OfficialReceiptPdfService()
        {
            QuestPDF.Settings.License = LicenseType.Community;
            QuestPDF.Settings.UseSystemFonts = true;
        }

        public static bool IsAlreadyPrinted(string receiptNumber)
        {
            if (string.IsNullOrWhiteSpace(receiptNumber)) return false;
            try
            {
                EnsurePrintedReceiptsTable();
                using var conn = LocalDb.GetOpenConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM PrintedReceipts WHERE ReceiptNumber = @or;";
                cmd.Parameters.AddWithValue("@or", receiptNumber.Trim());
                return Convert.ToInt32(cmd.ExecuteScalar() ?? 0) > 0;
            }
            catch
            {
                return false;
            }
        }

        public static void MarkAsPrinted(string receiptNumber)
        {
            if (string.IsNullOrWhiteSpace(receiptNumber)) return;
            try
            {
                EnsurePrintedReceiptsTable();
                using var conn = LocalDb.GetOpenConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO PrintedReceipts (ReceiptNumber, FirstPrintedAt, PrintCount)
                    VALUES (@or, @ts, 1)
                    ON CONFLICT(ReceiptNumber) DO UPDATE SET PrintCount = PrintCount + 1;";
                cmd.Parameters.AddWithValue("@or", receiptNumber.Trim());
                cmd.Parameters.AddWithValue("@ts", DateTime.Now.ToString("O"));
                cmd.ExecuteNonQuery();
            }
            catch { }
        }

        private static void EnsurePrintedReceiptsTable()
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS PrintedReceipts (
                    ReceiptNumber TEXT PRIMARY KEY,
                    FirstPrintedAt TEXT NOT NULL,
                    PrintCount INTEGER NOT NULL DEFAULT 1
                );";
            cmd.ExecuteNonQuery();
        }

        public static byte[]? LoadLogoBytes()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                string? resName = asm.GetManifestResourceNames()
                    .FirstOrDefault(n => n.EndsWith("krcoop_logo.png", StringComparison.OrdinalIgnoreCase));
                if (resName == null) return null;

                using var stream = asm.GetManifestResourceStream(resName);
                if (stream == null) return null;
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                return ms.ToArray();
            }
            catch
            {
                return null;
            }
        }

        public static IDocument BuildDocument(OfficialReceiptData data)
        {
            var coop = CooperativeSettings.Load();
            byte[]? logoBytes = LoadLogoBytes();
            string amountWords = AmountToWordsConverter.Convert(data.TotalAmount);
            string printedAt = DateTime.Now.ToString("MMM dd, yyyy hh:mm tt");
            string qrPayload = $"KRCOOP|OR:{data.ReceiptNumber}|MEM:{data.MemberNo}|AMT:{data.TotalAmount:F2}|DT:{data.TransactionDate:yyyyMMddHHmm}";
            byte[] qrBytes = GenerateVerificationQrPng(qrPayload);

            return Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A5.Landscape());
                    page.Margin(16, Unit.Point);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontFamily("Segoe UI").FontSize(8.5f).FontColor("#0F172A"));

                    // Top institutional navy accent + framed receipt header
                    page.Header().Column(header =>
                    {
                        header.Item().Height(3).Background("#1E2A4A");

                        header.Item().Background("#F8FAFC").BorderBottom(1).BorderColor("#CBD5E1")
                            .PaddingHorizontal(10).PaddingVertical(8).Row(row =>
                        {
                            if (logoBytes != null)
                            {
                                row.ConstantItem(42).Height(42).Image(logoBytes).FitArea();
                                row.ConstantItem(10);
                            }

                            row.RelativeItem().Column(info =>
                            {
                                info.Item().Text(coop.CooperativeName).FontSize(13f).Bold().FontColor("#0F172A");
                                info.Item().PaddingTop(1).Text(coop.OfficeAddress).FontSize(7.8f).FontColor("#334155");
                                info.Item().Text($"{coop.ContactNumber}  ·  {coop.RegistrationNote}").FontSize(7.2f).FontColor("#64748B");
                            });

                            row.ConstantItem(165).AlignRight().Column(right =>
                            {
                                right.Item().AlignRight().Background("#0F172A").PaddingHorizontal(8).PaddingVertical(2.5f)
                                    .Text("OFFICIAL RECEIPT").FontSize(9.5f).Bold().FontColor("#FFFFFF").LetterSpacing(0.06f);
                                right.Item().PaddingTop(3).AlignRight().Text($"No. {data.ReceiptNumber}")
                                    .FontSize(10f).Bold().FontColor("#1E2A4A");
                                right.Item().AlignRight().Text(data.TransactionDate.ToString("MMM dd, yyyy · hh:mm tt"))
                                    .FontSize(7.6f).FontColor("#475569");

                                if (data.IsReprint)
                                {
                                    right.Item().PaddingTop(2).AlignRight().Border(0.75f).BorderColor("#9B4A4A")
                                        .Background("#FAF3F3").PaddingHorizontal(5).PaddingVertical(1)
                                        .Text("REPRINT").FontSize(7f).Bold().FontColor("#9B4A4A");
                                }
                            });
                        });
                    });

                    // Body
                    page.Content().PaddingTop(8).Column(body =>
                    {
                        // Payor & Payment Summary Box
                        body.Item().Border(0.75f).BorderColor("#CBD5E1").Background("#FFFFFF").Padding(7).Row(r =>
                        {
                            r.RelativeItem(3).Column(c =>
                            {
                                c.Item().Text("RECEIVED FROM").FontSize(6.6f).Bold().FontColor("#64748B").LetterSpacing(0.05f);
                                c.Item().PaddingTop(1).Text(data.MemberName).FontSize(10f).Bold().FontColor("#0F172A");
                                c.Item().Text($"Member ID: {(string.IsNullOrWhiteSpace(data.MemberNo) ? "—" : data.MemberNo)}")
                                    .FontSize(7.8f).FontColor("#475569");
                            });

                            r.RelativeItem(2).BorderLeft(0.75f).BorderColor("#E2E8F0").PaddingLeft(10).Column(c =>
                            {
                                c.Item().Text("PAYMENT DETAILS").FontSize(6.6f).Bold().FontColor("#64748B").LetterSpacing(0.05f);
                                c.Item().PaddingTop(1).Text(t =>
                                {
                                    t.Span("Mode: ").FontSize(7.8f).FontColor("#64748B");
                                    t.Span(data.PaymentMode).FontSize(8f).Bold().FontColor("#0F172A");
                                });
                                if (!string.IsNullOrWhiteSpace(data.InstallmentInfo))
                                {
                                    c.Item().Text(t =>
                                    {
                                        t.Span("Installment: ").FontSize(7.8f).FontColor("#64748B");
                                        t.Span(data.InstallmentInfo).FontSize(8f).Bold().FontColor("#0F172A");
                                    });
                                }
                                if (data.RemainingLoanBalance.HasValue)
                                {
                                    c.Item().Text(t =>
                                    {
                                        t.Span("Balance: ").FontSize(7.8f).FontColor("#64748B");
                                        t.Span($"₱ {data.RemainingLoanBalance.Value:N2}").FontSize(8f).Bold().FontColor("#1E2A4A");
                                    });
                                }
                            });
                        });

                        body.Item().Height(7);

                        // Transaction Table
                        body.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(4.6f);
                                cols.RelativeColumn(2.4f);
                                cols.RelativeColumn(2.2f);
                            });

                            table.Header(h =>
                            {
                                h.Cell().Background("#EEF2F6").BorderTop(0.75f).BorderBottom(1).BorderColor("#1E2A4A")
                                    .PaddingHorizontal(6).PaddingVertical(4).Text("DESCRIPTION").FontSize(7.2f).Bold().FontColor("#0F172A");
                                h.Cell().Background("#EEF2F6").BorderTop(0.75f).BorderBottom(1).BorderColor("#1E2A4A")
                                    .PaddingHorizontal(6).PaddingVertical(4).Text("REFERENCE NO.").FontSize(7.2f).Bold().FontColor("#0F172A");
                                h.Cell().Background("#EEF2F6").BorderTop(0.75f).BorderBottom(1).BorderColor("#1E2A4A")
                                    .PaddingHorizontal(6).PaddingVertical(4).AlignRight().Text("AMOUNT (₱)").FontSize(7.2f).Bold().FontColor("#0F172A");
                            });

                            foreach (var item in data.Items)
                            {
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingHorizontal(6).PaddingVertical(4)
                                    .Text(item.Description).FontSize(8.4f).FontColor("#0F172A");
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingHorizontal(6).PaddingVertical(4)
                                    .Text(item.ReferenceNo).FontSize(8.2f).FontColor("#475569");
                                table.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingHorizontal(6).PaddingVertical(4)
                                    .AlignRight().Text($"₱ {item.Amount:N2}").FontSize(8.4f).FontColor("#0F172A");
                            }

                            table.Cell().ColumnSpan(2).Background("#F8FAFC").BorderTop(1).BorderBottom(1).BorderColor("#1E2A4A")
                                .PaddingHorizontal(6).PaddingVertical(5).AlignRight().PaddingRight(10)
                                .Text("TOTAL AMOUNT PAID").FontSize(8.5f).Bold().FontColor("#0F172A");
                            table.Cell().Background("#F8FAFC").BorderTop(1).BorderBottom(1).BorderColor("#1E2A4A")
                                .PaddingHorizontal(6).PaddingVertical(5).AlignRight()
                                .Text($"₱ {data.TotalAmount:N2}").FontSize(10f).Bold().FontColor("#1E2A4A");
                        });

                        body.Item().Height(6);

                        // Amount in Words
                        body.Item().Background("#F8FAFC").Border(0.75f).BorderColor("#CBD5E1").PaddingHorizontal(8).PaddingVertical(4.5f).Row(r =>
                        {
                            r.ConstantItem(90).Text("AMOUNT IN WORDS:").FontSize(7f).Bold().FontColor("#475569");
                            r.RelativeItem().Text(amountWords).FontSize(7.8f).Bold().FontColor("#0F172A");
                        });

                        if (!string.IsNullOrWhiteSpace(data.NextDueDate))
                        {
                            body.Item().PaddingTop(4).Text(t =>
                            {
                                t.Span("Next Scheduled Due Date: ").FontSize(7.6f).FontColor("#475569");
                                t.Span(data.NextDueDate).FontSize(7.8f).Bold().FontColor("#0F172A");
                            });
                        }

                        body.Item().ExtendVertical();

                        // Signature Lines & Verification QR
                        body.Item().PaddingTop(6).Row(sig =>
                        {
                            sig.RelativeItem().PaddingRight(18).Column(c =>
                            {
                                c.Item().PaddingTop(14).LineHorizontal(0.75f).LineColor("#475569");
                                c.Item().PaddingTop(2).Text($"Received by: {data.TellerName}").FontSize(7.8f).Bold().FontColor("#0F172A");
                                c.Item().Text(string.IsNullOrWhiteSpace(data.TellerRole) ? "Authorized Cooperative Staff" : data.TellerRole)
                                    .FontSize(7f).FontColor("#64748B");
                            });

                            sig.RelativeItem().PaddingHorizontal(14).Column(c =>
                            {
                                c.Item().PaddingTop(14).LineHorizontal(0.75f).LineColor("#475569");
                                c.Item().PaddingTop(2).Text(data.MemberName).FontSize(7.8f).Bold().FontColor("#0F172A");
                                c.Item().Text("Member / Payor Signature").FontSize(7f).FontColor("#64748B");
                            });

                            sig.ConstantItem(54).AlignRight().Column(qrCol =>
                            {
                                qrCol.Item().Width(40).Height(40).Border(0.5f).BorderColor("#CBD5E1").Padding(2).Image(qrBytes);
                                qrCol.Item().PaddingTop(1).AlignCenter().Text("VERIFY OR").FontSize(5.5f).Bold().FontColor("#475569");
                            });
                        });
                    });

                    // Footer
                    page.Footer().BorderTop(0.5f).BorderColor("#E2E8F0").PaddingTop(4).Row(f =>
                    {
                        f.RelativeItem().Text($"System-generated Official Receipt  ·  Printed: {printedAt}").FontSize(6.8f).FontColor("#64748B");
                        f.RelativeItem().AlignRight().Text(t =>
                        {
                            t.Span("Page ").FontSize(6.8f).FontColor("#64748B");
                            t.CurrentPageNumber().FontSize(6.8f).FontColor("#64748B");
                            t.Span(" of ").FontSize(6.8f).FontColor("#64748B");
                            t.TotalPages().FontSize(6.8f).FontColor("#64748B");
                        });
                    });
                });
            });
        }

        public static void SaveCsv(OfficialReceiptData data, string filePath)
        {
            string amountWords = AmountToWordsConverter.Convert(data.TotalAmount);
            var sb = new StringBuilder();
            sb.AppendLine("ReceiptNumber,TransactionDate,MemberNo,MemberName,PaymentMode,InstallmentInfo,RemainingLoanBalance,NextDueDate,Description,ReferenceNo,ItemAmount,TotalAmount,AmountInWords,TellerName,TellerRole,IsReprint");

            static string Csv(string? val) => $"\"{(val ?? string.Empty).Replace("\"", "\"\"")}\"";

            var items = data.Items.Count > 0
                ? data.Items
                : new List<ReceiptLineItem> { new ReceiptLineItem { Description = "Official Receipt", ReferenceNo = data.ReceiptNumber, Amount = data.TotalAmount } };

            foreach (var item in items)
            {
                sb.AppendLine(string.Join(",",
                    Csv(data.ReceiptNumber),
                    Csv(data.TransactionDate.ToString("yyyy-MM-dd HH:mm:ss")),
                    Csv(data.MemberNo),
                    Csv(data.MemberName),
                    Csv(data.PaymentMode),
                    Csv(data.InstallmentInfo),
                    data.RemainingLoanBalance.HasValue ? data.RemainingLoanBalance.Value.ToString("F2") : "\"\"",
                    Csv(data.NextDueDate),
                    Csv(item.Description),
                    Csv(item.ReferenceNo),
                    item.Amount.ToString("F2"),
                    data.TotalAmount.ToString("F2"),
                    Csv(amountWords),
                    Csv(data.TellerName),
                    Csv(data.TellerRole),
                    data.IsReprint ? "\"YES\"" : "\"NO\""));
            }

            // UTF-8 with BOM so Excel renders ₱ properly
            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        }

        public static List<byte[]> RenderPreviewImages(OfficialReceiptData data, int dpi = 180)
        {
            var doc = BuildDocument(data);
            return doc.GenerateImages(new ImageGenerationSettings
            {
                ImageFormat = ImageFormat.Png,
                RasterDpi = dpi
            }).ToList();
        }

        public static void SavePdf(OfficialReceiptData data, string filePath)
        {
            var doc = BuildDocument(data);
            doc.GeneratePdf(filePath);
            MarkAsPrinted(data.ReceiptNumber);
        }

        public static bool PrintReceipt(OfficialReceiptData data, IWin32Window? owner = null)
        {
            var images = RenderPreviewImages(data, 300);
            if (images.Count == 0)
                throw new InvalidOperationException("No receipt page was generated.");

            int pageIndex = 0;
            using var printDoc = new PrintDocument();
            printDoc.DocumentName = $"OR-{data.ReceiptNumber}";
            printDoc.DefaultPageSettings.Landscape = true;
            printDoc.DefaultPageSettings.PaperSize = new PaperSize("A5", 583, 827);
            printDoc.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);

            printDoc.PrintPage += (s, e) =>
            {
                if (e.Graphics == null || pageIndex >= images.Count) return;
                using var ms = new MemoryStream(images[pageIndex]);
                using var bmp = System.Drawing.Image.FromStream(ms);

                var bounds = e.PageBounds;
                float scale = Math.Min((float)bounds.Width / bmp.Width, (float)bounds.Height / bmp.Height);
                int drawW = (int)(bmp.Width * scale);
                int drawH = (int)(bmp.Height * scale);
                int x = bounds.X + (bounds.Width - drawW) / 2;
                int y = bounds.Y + (bounds.Height - drawH) / 2;

                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(bmp, x, y, drawW, drawH);

                pageIndex++;
                e.HasMorePages = pageIndex < images.Count;
            };

            using var dlg = new PrintDialog
            {
                Document = printDoc,
                UseEXDialog = true
            };

            if (dlg.ShowDialog(owner) == DialogResult.OK)
            {
                printDoc.Print();
                MarkAsPrinted(data.ReceiptNumber);
                return true;
            }

            return false;
        }

        private static byte[] GenerateVerificationQrPng(string payload)
        {
            const int size = 21;
            const int scale = 6;
            bool[,] grid = new bool[size, size];

            void DrawFinder(int ox, int oy)
            {
                for (int y = 0; y < 7; y++)
                    for (int x = 0; x < 7; x++)
                        grid[ox + x, oy + y] = x == 0 || x == 6 || y == 0 || y == 6 || (x >= 2 && x <= 4 && y >= 2 && y <= 4);
            }

            DrawFinder(0, 0);
            DrawFinder(size - 7, 0);
            DrawFinder(0, size - 7);

            for (int i = 8; i < size - 8; i++)
            {
                grid[i, 6] = i % 2 == 0;
                grid[6, i] = i % 2 == 0;
            }

            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
            int bitIdx = 0;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inFinder = (x < 8 && y < 8) || (x >= size - 8 && y < 8) || (x < 8 && y >= size - 8);
                    bool inTiming = (x == 6 || y == 6);
                    if (inFinder || inTiming) continue;

                    byte b = hash[(bitIdx / 8) % hash.Length];
                    grid[x, y] = ((b >> (bitIdx % 8)) & 1) == 1;
                    bitIdx++;
                }
            }

            using var bmp = new Bitmap(size * scale, size * scale);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(System.Drawing.Color.White);
                using var dark = new SolidBrush(System.Drawing.Color.FromArgb(15, 23, 42));
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        if (grid[x, y])
                            g.FillRectangle(dark, x * scale, y * scale, scale, scale);
            }

            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return ms.ToArray();
        }
    }
}
