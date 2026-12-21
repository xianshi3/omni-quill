using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using OmniQuill.Resume;
using OmniQuill.Resume.Models;
using OmniQuill.Services;
using PdfSharpCore;
using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;

namespace OmniQuill.Resume
{
    /// <summary>
    /// Renders a structured resume directly to PDF (CJK-aware wrapping, pagination,
    /// template accents and optional embedded photo).
    /// </summary>
    public sealed class ResumePdfService
    {
        private const double PtPerMm = 2.83465;
        private const string DefaultFont = "SimSun";

        static ResumePdfService()
        {
            // Ensures the shared SimSun font resolver is registered once (shared with Markdown export).
            PdfFontRegistry.EnsureRegistered();
        }

        private sealed class Canvas
        {
            public required PdfDocument Pdf { get; init; }
            public required PdfPage Page { get; set; }
            public required XGraphics Gfx { get; set; }
            public required string PageSize { get; init; }
            public double MarginLeft { get; set; }
            public double MarginRight { get; set; }
            public double MarginTop { get; set; }
            public double MarginBottom { get; set; }
            // Bounds restored whenever a new page is added (the main column for multi-page layouts).
            public double MainLeft { get; set; }
            public double MainRight { get; set; }
            public double MainTop { get; set; }
            public double MainBottom { get; set; }
            public required XColor Theme { get; init; }
            public required XColor Secondary { get; init; }
            public required XColor TextColor { get; init; }
            public required string FontName { get; init; }
            public required double BaseSize { get; init; }
            public required double HeaderSize { get; init; }
            public required double SubheaderSize { get; init; }
            public required double LineSpacingFactor { get; init; }
            public required double SectionGap { get; init; }
            public required double ItemGap { get; init; }
            public required string Locale { get; init; }
            public required GlobalSettings Settings { get; init; }
            public required string TemplateId { get; init; }
            /// <summary>When &gt; 0, rendering stops as soon as it would overflow this many pages.</summary>
            public int MaxPages { get; set; }
            /// <summary>Width of the full-page coloured sidebar (modern template); 0 when unused.</summary>
            public double SidebarWidthPt { get; set; }
            /// <summary>True while drawing white-on-theme content inside the modern sidebar.</summary>
            public bool SidebarStyle { get; set; }
            /// <summary>True while drawing white-on-theme content inside the creative header band.</summary>
            public bool BandHeader { get; set; }

            public double PageWidth => Page.Width.Point;
            public double PageHeight => Page.Height.Point;
            /// <summary>True while drawing on a coloured surface (creative band / modern sidebar).</summary>
            public bool OnColorBackground => SidebarStyle || BandHeader;
            public XColor TitleColor => OnColorBackground ? ContrastText(Theme, TextColor) : TextColor;
            public XColor BodyColor => OnColorBackground ? ContrastText(Theme, TextColor) : TextColor;
            public XColor MetaColor => OnColorBackground ? MixColor(ContrastText(Theme, TextColor), Theme, 0.78) : Secondary;
            public XColor AccentColor => OnColorBackground ? ContrastText(Theme, TextColor) : ReadableAccent(Theme, TextColor);
            public double Left => MarginLeft;
            public double Right => PageWidth - MarginRight;
            public double ContentWidth => Math.Max(20, Right - Left);
            public double Bottom => PageHeight - MarginBottom;
            public double Y { get; set; }

            public Canvas CloneFor(PdfDocument pdf, PdfPage page) => new()
            {
                Pdf = pdf,
                Page = page,
                Gfx = XGraphics.FromPdfPage(page),
                PageSize = PageSize,
                MarginLeft = MarginLeft,
                MarginRight = MarginRight,
                MarginTop = MarginTop,
                MarginBottom = MarginBottom,
                MainLeft = MainLeft,
                MainRight = MainRight,
                MainTop = MainTop,
                MainBottom = MainBottom,
                Theme = Theme,
                Secondary = Secondary,
                TextColor = TextColor,
                FontName = FontName,
                BaseSize = BaseSize,
                HeaderSize = HeaderSize,
                SubheaderSize = SubheaderSize,
                LineSpacingFactor = LineSpacingFactor,
                SectionGap = SectionGap,
                ItemGap = ItemGap,
                Locale = Locale,
                Settings = Settings,
                TemplateId = TemplateId,
                MaxPages = MaxPages,
                SidebarWidthPt = SidebarWidthPt,
                SidebarStyle = SidebarStyle,
                BandHeader = BandHeader,
                Y = Y,
            };

            public void Ensure(double needed)
            {
                if (Y + needed > Bottom)
                {
                    if (MaxPages > 0 && Pdf.PageCount >= MaxPages)
                        throw new PageLimitExceededException();
                    var page = Pdf.AddPage();
                    SetPageSize(page, PageSize);
                    Page = page;
                    Gfx = XGraphics.FromPdfPage(page);
                    MarginLeft = MainLeft;
                    MarginRight = MainRight;
                    MarginTop = MainTop;
                    MarginBottom = MainBottom;
                    SidebarStyle = false;
                    BandHeader = false;
                    Y = MarginTop;
                    if (SidebarWidthPt > 0)
                        Gfx.DrawRectangle(new XSolidBrush(Theme), 0, 0, SidebarWidthPt, PageHeight);
                }
            }
        }

        /// <summary>Thrown internally when a page-count probe overflows its page limit.</summary>
        private sealed class PageLimitExceededException : Exception { }

        /// <summary>
        /// Renders the resume in memory and returns how many pages it occupies with the given
        /// export settings. By default it only answers "one page or more" (fast, stops at the
        /// first overflow); pass <paramref name="exact"/> = true to count every page.
        /// </summary>
        public int CountPages(ResumeDocument resume, string pageSize = "A4", double pageMargin = 15,
            string? locale = null, bool exact = false)
        {
            try
            {
                var pdf = BuildPdf(resume, pageSize, pageMargin, "SimSun", locale, maxPages: exact ? 0 : 1);
                return pdf.PageCount;
            }
            catch (PageLimitExceededException)
            {
                return 2;
            }
        }

        public void ConvertResumeToPdf(ResumeDocument resume, Stream outputStream,
            string pageSize = "A4", double pageMargin = 15, string exportFont = "SimSun", string? locale = null)
        {
            var pdf = BuildPdf(resume, pageSize, pageMargin, exportFont, locale);
            pdf.Save(outputStream);
        }

        private static PdfDocument BuildPdf(ResumeDocument resume, string pageSize, double pageMargin,
            string exportFont, string? locale, int maxPages = 0)
        {
            ResumeOperations.NormalizeDocument(resume);
            var lang = ResumeOperations.NormalizeLanguage(locale ?? ResumeOperations.DetectLanguage(resume));
            var template = ResumeTemplates.Resolve(resume.TemplateId);
            var settings = resume.GlobalSettings;

            var theme = ParseColor(settings.ThemeColor, ParseColor(template.Primary, XColors.Black));
            var secondary = ParseColor(template.Secondary, XColor.FromArgb(107, 114, 128));
            var textColor = ParseColor(template.TextColor, XColor.FromArgb(33, 37, 41));

            var basePt = Math.Clamp(settings.BaseFontSize * 0.7, 7.5, 22);
            var headerPt = Math.Clamp(settings.HeaderSize * 0.72, 9, 30);
            var subheaderPt = Math.Clamp(settings.SubheaderSize * 0.7, 8, 26);
            var pdfFont = ChoosePdfFont(resume, settings, template.Id);
            var sectionGap = Math.Clamp(settings.SectionSpacing * 0.9, 4, 40);
            if (template.Id == "timeline") sectionGap = Math.Max(12, sectionGap);

            var pdf = new PdfDocument();
            var page = pdf.AddPage();
            SetPageSize(page, pageSize);
            var marginPt = Math.Max(5, pageMargin) * PtPerMm;

            var canvas = new Canvas
            {
                Pdf = pdf,
                Page = page,
                Gfx = XGraphics.FromPdfPage(page),
                PageSize = pageSize,
                MarginLeft = marginPt,
                MarginRight = marginPt,
                MarginTop = marginPt,
                MarginBottom = marginPt,
                MainLeft = marginPt,
                MainRight = marginPt,
                MainTop = marginPt,
                MainBottom = marginPt,
                Theme = theme,
                Secondary = secondary,
                TextColor = textColor,
                FontName = pdfFont,
                BaseSize = basePt,
                HeaderSize = headerPt,
                SubheaderSize = subheaderPt,
                LineSpacingFactor = Math.Clamp(settings.LineHeight * 0.9, 1.15, 1.85),
                SectionGap = sectionGap,
                ItemGap = Math.Clamp(settings.ParagraphSpacing * 0.7, 2, 24),
                Locale = lang,
                Settings = settings,
                TemplateId = template.Id,
                MaxPages = maxPages,
                Y = marginPt,
            };

            if (template.Id == "modern" && TryRenderModern(canvas, resume, template))
                return pdf;

            if (template.Id == "creative")
            {
                RenderCreative(canvas, resume, template);
                return pdf;
            }

            RenderHeader(canvas, resume, template);
            if (template.Id == "timeline")
            {
                // Leave room for the timeline gutter on the left (28px in the preview ≈ 21pt).
                canvas.MarginLeft += 21;
                canvas.MainLeft += 21;
                canvas.Y += 2;
            }
            RenderSections(canvas, resume);
            return pdf;
        }

        // -----------------------------------------------------------------
        // Template-specific page structures
        // -----------------------------------------------------------------

        /// <summary>Renders the modern two-column template: a full-height theme sidebar (basic info +
        /// education) and the remaining sections in the main column. Falls back to the standard single
        /// column layout when the sidebar content does not fit on the first page.</summary>
        private static bool TryRenderModern(Canvas c, ResumeDocument resume, ResumeTemplateInfo template)
        {
            var enabled = EnabledSections(resume);
            var basicEnabled = enabled.Any(s => s.Id == "basic");
            var eduSection = enabled.FirstOrDefault(s => s.Id == "education");
            var hasEducation = eduSection != null && resume.Education.Any(e => e.Visible);
            if (!basicEnabled && !hasEducation) return false;

            const double sidePad = 15, mainPad = 18, topPad = 21, bottomPad = 21, sectionExtra = 10;
            var sidebarWidth = c.PageWidth / 3.0;

            // Measure the sidebar on a scratch page; fall back if it overflows one page.
            var scratch = CreateScratch(c);
            ConfigureModernSidebar(scratch, sidebarWidth, sidePad, topPad, bottomPad);
            RenderModernSidebar(scratch, resume, template, basicEnabled, hasEducation, eduSection, sectionExtra);
            if (scratch.Pdf.PageCount > 1 || scratch.Y > scratch.Bottom + 0.5) return false;

            ConfigureModernSidebar(c, sidebarWidth, sidePad, topPad, bottomPad);
            c.SidebarWidthPt = sidebarWidth;
            c.Gfx.DrawRectangle(new XSolidBrush(c.Theme), 0, 0, sidebarWidth, c.PageHeight);
            RenderModernSidebar(c, resume, template, basicEnabled, hasEducation, eduSection, sectionExtra);

            // Switch to the main column; new pages keep the sidebar background and main column bounds.
            c.MarginLeft = sidebarWidth + mainPad;
            c.MarginRight = mainPad;
            c.MarginTop = topPad;
            c.MarginBottom = bottomPad;
            c.MainLeft = c.MarginLeft;
            c.MainRight = mainPad;
            c.MainTop = topPad;
            c.MainBottom = bottomPad;
            c.SidebarStyle = false;
            c.Y = topPad;
            RenderSections(c, resume, s => s.Id != "education", suppressFirstGap: true);
            return true;
        }

        private static void ConfigureModernSidebar(Canvas c, double sidebarWidth, double sidePad, double topPad, double bottomPad)
        {
            c.MarginLeft = sidePad;
            c.MarginRight = c.PageWidth - sidebarWidth + sidePad;
            c.MarginTop = topPad;
            c.MarginBottom = bottomPad;
            c.MainLeft = sidePad;
            c.MainRight = c.MarginRight;
            c.MainTop = topPad;
            c.MainBottom = bottomPad;
            c.SidebarStyle = true;
            c.Y = topPad;
        }

        private static void RenderModernSidebar(Canvas c, ResumeDocument resume, ResumeTemplateInfo template,
            bool basicEnabled, bool hasEducation, MenuSection? eduSection, double sectionExtra)
        {
            var startY = c.Y;
            if (basicEnabled) RenderHeader(c, resume, template);
            if (hasEducation)
            {
                var title = ResumeText.Text(eduSection!.Title);
                if (title.Length == 0)
                    title = ResumeOperations.LocalSectionTitle("education", ResumeOperations.NormalizeLanguage(c.Locale));
                if (c.Y > startY + 1) c.Y += sectionExtra;
                DrawSection(c, title, () => DrawEducation(c, resume), noGap: true);
            }
        }

        /// <summary>Renders the creative template with a rounded, theme-coloured header band.</summary>
        private static void RenderCreative(Canvas c, ResumeDocument resume, ResumeTemplateInfo template)
        {
            const double bandPaddingTop = 22.5, bandPaddingBottom = 22.5, corner = 18, gapAfterBand = 16.5;

            // Measure the header on a scratch page so the band can be painted behind it.
            var scratch = CreateScratch(c);
            scratch.MarginTop = bandPaddingTop;
            scratch.BandHeader = true;
            scratch.Y = bandPaddingTop;
            RenderHeader(scratch, resume, template);
            var bandBottom = Math.Min(c.PageHeight - c.MarginBottom, scratch.Y + bandPaddingBottom);
            DrawBottomRoundedBand(c.Gfx, c.PageWidth, bandBottom, corner, c.Theme);

            c.MarginTop = bandPaddingTop;
            c.BandHeader = true;
            c.Y = bandPaddingTop;
            RenderHeader(c, resume, template);
            c.BandHeader = false;
            c.MarginTop = c.MainTop;
            c.Y = bandBottom + gapAfterBand;
            RenderSections(c, resume);
        }

        private static void DrawBottomRoundedBand(XGraphics gfx, double pageWidth, double height, double radius, XColor color)
        {
            radius = Math.Min(radius, Math.Min(height, pageWidth / 2));
            var path = new XGraphicsPath();
            path.AddMove(0, 0);
            path.AddLine(0, 0, pageWidth, 0);
            path.AddLine(pageWidth, 0, pageWidth, height - radius);
            path.AddArc(new XRect(pageWidth - 2 * radius, height - 2 * radius, 2 * radius, 2 * radius), 0, 90);
            path.AddLine(pageWidth - radius, height, radius, height);
            path.AddArc(new XRect(0, height - 2 * radius, 2 * radius, 2 * radius), 90, 90);
            path.AddLine(0, height - radius, 0, 0);
            path.CloseFigure();
            gfx.DrawPath(new XSolidBrush(color), path);
        }

        // -----------------------------------------------------------------
        // Header
        // -----------------------------------------------------------------

        private static double NameFontSize(Canvas c, string templateId) => templateId switch
        {
            "editorial" => Math.Clamp(c.HeaderSize * 2.2, 20, 42),
            "swiss" => Math.Clamp(c.HeaderSize * 2.2, 20, 40),
            _ => Math.Clamp(c.HeaderSize * 1.72, 18, 36),
        };

        private static double HeadlineFontSize(Canvas c, string templateId) => templateId switch
        {
            "editorial" => c.SubheaderSize,
            "swiss" => Math.Max(8, c.BaseSize * 0.82),
            _ => Math.Max(10.5, c.SubheaderSize),
        };

        private static void RenderHeader(Canvas c, ResumeDocument resume, ResumeTemplateInfo template)
        {
            var basic = resume.Basic;
            var en = ResumeOperations.IsEnglish(c.Locale);
            var sidebar = c.SidebarStyle;
            var onColor = sidebar || c.BandHeader;
            var layout = sidebar ? "left" : (basic.Layout ?? template.Layout ?? "left").Trim().ToLowerInvariant();
            var center = !sidebar && layout == "center";
            var swiss = template.Id == "swiss" && !onColor;

            var fieldOrder = basic.FieldOrder.Count > 0 ? basic.FieldOrder : ResumeOperations.DefaultFieldOrder(c.Locale);
            var nameField = fieldOrder.FirstOrDefault(f => string.Equals(f.Key, "name", StringComparison.Ordinal));
            var titleField = fieldOrder.FirstOrDefault(f => string.Equals(f.Key, "title", StringComparison.Ordinal));
            var name = nameField?.Visible == false ? "" : ResumeText.Text(basic.Name);
            var headline = titleField?.Visible == false ? "" : ResumeText.Text(basic.Title);

            // Optional photo (with the same corner radius options as the preview/HTML export).
            var photoBytes = TryDecodeDataImage(basic.Photo);
            double photoW = 0, photoH = 0, photoRadius = 0;
            XImage? image = null;
            if (photoBytes != null && basic.PhotoConfig.Visible != false)
            {
                photoW = Math.Clamp(basic.PhotoConfig.Width * 0.7, 42, 96);
                var ratio = basic.PhotoConfig.Height > 0 ? basic.PhotoConfig.Height / basic.PhotoConfig.Width : 1.25;
                photoH = Math.Clamp(photoW * ratio, 42, 140);
                photoRadius = basic.PhotoConfig.BorderRadius switch
                {
                    "medium" => 6,
                    "full" => Math.Min(photoW, photoH) / 2,
                    "custom" => Math.Clamp(basic.PhotoConfig.CustomBorderRadius * 0.75, 0, 300),
                    _ => 0,
                };
                try { image = XImage.FromStream(() => new MemoryStream(photoBytes)); } catch { image = null; }
            }
            if (image == null) photoW = photoH = 0;

            double fullWidth = c.ContentWidth;
            double textWidth = fullWidth;
            double startY = c.Y;

            var photoOffsetX = basic.PhotoConfig.OffsetX * 0.7;
            var photoOffsetY = basic.PhotoConfig.OffsetY * 0.7;
            if (image != null && !center && !sidebar)
            {
                textWidth = fullWidth - photoW - 12;
            }

            // Text colours: white-ish on the creative band / modern sidebar, theme-aware for light themes.
            var darkText = ContrastText(c.Theme, c.TextColor);
            var nameColor = onColor ? darkText : c.TextColor;
            var subtleColor = onColor ? MixColor(darkText, c.Theme, 0.82) : c.Secondary;
            var nameBrush = new XSolidBrush(nameColor);
            var subtleBrush = new XSolidBrush(subtleColor);
            var headlineColor = swiss ? ParseColor("#94A3B8", c.Secondary) : subtleColor;
            var headlineBrush = new XSolidBrush(headlineColor);
            var headlineText = swiss ? headline.ToUpperInvariant() : headline;

            var nameFont = new XFont(c.FontName, NameFontSize(c, template.Id), XFontStyle.Bold);
            double nameLineH = MeasureLineHeight(c.Gfx, nameFont);
            var headlineFont = new XFont(c.FontName, HeadlineFontSize(c, template.Id),
                swiss ? XFontStyle.Bold : XFontStyle.Regular);
            double headlineLineH = MeasureLineHeight(c.Gfx, headlineFont);
            var contactFont = new XFont(c.FontName, Math.Max(8, c.BaseSize * 0.88), XFontStyle.Regular);
            double contactLineH = MeasureLineHeight(c.Gfx, contactFont);

            var contacts = BuildContactLines(resume, en, c.Locale);
            var contactRows = sidebar
                ? LayoutStackedContacts(c, contacts, contactFont, textWidth)
                : center
                    ? LayoutCenteredContacts(c, contacts, contactFont, fullWidth)
                    : LayoutGridContacts(c, contacts, contactFont, textWidth);

            double contactsHeight = contactRows.TotalHeight;
            double headerNeeded = 0;
            if (image != null && (center || sidebar)) headerNeeded += photoH + 8;
            if (name.Length > 0) headerNeeded += WrapText(c.Gfx, name, nameFont, center ? fullWidth : textWidth).Count * nameLineH * 1.08 + 2;
            if (headlineText.Length > 0) headerNeeded += WrapText(c.Gfx, headlineText, headlineFont, center ? fullWidth : textWidth).Count * headlineLineH * 1.3;
            headerNeeded += contactsHeight + 10;
            if (!sidebar) c.Ensure(Math.Min(headerNeeded, c.PageHeight - c.MarginTop - c.MarginBottom));
            startY = c.Y;

            if (image != null)
            {
                if (sidebar)
                {
                    DrawPhoto(c, image, c.Left + photoOffsetX, c.Y + photoOffsetY, photoW, photoH, photoRadius);
                    c.Y += photoH + 8;
                }
                else if (center)
                {
                    var photoX = c.Left + (fullWidth - photoW) / 2;
                    DrawPhoto(c, image, photoX + photoOffsetX, c.Y + photoOffsetY, photoW, photoH, photoRadius);
                    c.Y += photoH + 8;
                }
                else
                {
                    DrawPhoto(c, image, c.Right - photoW + photoOffsetX, startY + photoOffsetY, photoW, photoH, photoRadius);
                }
            }

            var contentLeft = c.Left;
            var contentWidth = center ? fullWidth : textWidth;
            if (swiss)
            {
                contentLeft += 13.5;
                contentWidth = Math.Max(40, contentWidth - 13.5);
            }

            var identityTop = c.Y;
            if (name.Length > 0)
            {
                var lineSpacing = nameLineH * 1.08;
                foreach (var line in WrapText(c.Gfx, name, nameFont, contentWidth))
                {
                    c.Ensure(lineSpacing);
                    DrawAligned(c, line, nameFont, nameBrush, contentLeft, contentWidth, lineSpacing, center);
                }
                c.Y += 2;
            }
            if (headlineText.Length > 0)
            {
                var lineSpacing = headlineLineH * 1.3;
                foreach (var line in WrapText(c.Gfx, headlineText, headlineFont, contentWidth))
                {
                    c.Ensure(lineSpacing);
                    DrawAligned(c, line, headlineFont, headlineBrush, contentLeft, contentWidth, lineSpacing, center);
                }
            }
            var identityBottom = c.Y;

            if (swiss)
            {
                // Vertical theme accent bar to the left of the name/title block.
                var barHeight = Math.Max(18, identityBottom - identityTop - 4);
                c.Gfx.DrawRectangle(new XSolidBrush(c.AccentColor), contentLeft - 13.5, identityTop + 3, 3.75, barHeight);
            }

            if (contacts.Count > 0)
            {
                c.Y += 4;
                DrawContactRows(c, contactRows, contactFont, contactLineH, contentLeft, contentWidth, center, subtleBrush);
            }

            if (!center && !sidebar && image != null)
            {
                c.Y = Math.Max(c.Y, startY + photoH);
                c.Y += 4;
            }
            else
            {
                c.Y += 4;
            }

            if (onColor) return; // creative band / modern sidebar have no bottom rule

            // Decorative rule under header for classic / editorial / left-right templates
            if (c.TemplateId is "classic" or "editorial" or "left-right" or "modern")
            {
                c.Ensure(8);
                var pen = new XPen(c.AccentColor, c.TemplateId == "editorial" ? 2.2 : 0.9);
                c.Gfx.DrawLine(pen, c.Left, c.Y + 2, c.Right, c.Y + 2);
                c.Y += 8;
            }
        }

        private static List<string> BuildContactLines(ResumeDocument resume, bool en, string locale)
        {
            var basic = resume.Basic;
            var items = new List<string>();
            var fieldOrder = basic.FieldOrder.Count > 0 ? basic.FieldOrder : ResumeOperations.DefaultFieldOrder(locale);
            foreach (var field in fieldOrder)
            {
                var key = field.Key ?? "";
                if (key is "name" or "title") continue;
                if (field.Visible == false) continue;
                var raw = key switch
                {
                    "employementStatus" => ResumeText.Text(basic.EmployementStatus),
                    "birthDate" => ResumeText.Text(basic.BirthDate),
                    "email" => ResumeText.Text(basic.Email),
                    "phone" => ResumeText.Text(basic.Phone),
                    "location" => ResumeText.Text(basic.Location),
                    _ => "",
                };
                if (raw.Length == 0) continue;
                var value = key == "birthDate" ? ResumeText.FormatDateString(raw, locale, resume.GlobalSettings.DateFormat) : raw;
                if (value.Length == 0) continue;
                var label = ResumeText.Text(field.Label);
                if (label.Length == 0) label = key switch
                {
                    "employementStatus" => en ? "Status" : "状态",
                    "birthDate" => en ? "Birth Date" : "生日",
                    "email" => en ? "Email" : "邮箱",
                    "phone" => en ? "Phone" : "电话",
                    "location" => en ? "Location" : "所在地",
                    _ => key,
                };
                items.Add($"{label}: {value}");
            }
            foreach (var field in basic.CustomFields)
            {
                if (!field.Visible) continue;
                var display = ResumeText.GetCustomFieldDisplayText(field.Label, field.Value, field.DisplayLabel);
                if (display.Length == 0) continue;
                var showPrefix = ResumeText.ShouldShowCustomFieldLabelPrefix(field.Label, field.DisplayLabel);
                items.Add(showPrefix ? $"{ResumeText.Text(field.Label)}: {display}" : display);
            }
            return items;
        }

        private sealed class ContactLayout
        {
            public List<List<(double X, List<string> Lines)>> Rows { get; } = new();
            public bool SingleColumn { get; init; }
            public double RowGap { get; init; } = 3;
            public double LineSpacing { get; init; }
            public double TotalHeight { get; set; }
        }

        private static ContactLayout LayoutGridContacts(Canvas c, List<string> contacts, XFont font, double width)
        {
            var lineH = MeasureLineHeight(c.Gfx, font);
            var layout = new ContactLayout { SingleColumn = false, LineSpacing = lineH * 1.25, RowGap = 2 };
            const double columnGap = 14;
            var colWidth = (width - columnGap) / 2;
            var wrapped = contacts.Select(item => WrapText(c.Gfx, item, font, colWidth)).ToList();
            double total = 0;
            for (int i = 0; i < wrapped.Count; i += 2)
            {
                var leftLines = wrapped[i];
                var rightLines = i + 1 < wrapped.Count ? wrapped[i + 1] : new List<string>();
                var row = new List<(double, List<string>)> { (c.Left, leftLines) };
                if (rightLines.Count > 0) row.Add((c.Left + colWidth + columnGap, rightLines));
                layout.Rows.Add(row);
                total += Math.Max(leftLines.Count, rightLines.Count) * layout.LineSpacing + layout.RowGap;
            }
            layout.TotalHeight = total;
            return layout;
        }

        private static ContactLayout LayoutStackedContacts(Canvas c, List<string> contacts, XFont font, double width)
        {
            var lineH = MeasureLineHeight(c.Gfx, font);
            var layout = new ContactLayout { SingleColumn = true, LineSpacing = lineH * 1.3, RowGap = 2 };
            double total = 0;
            foreach (var item in contacts)
            {
                var lines = WrapText(c.Gfx, item, font, width);
                layout.Rows.Add(new List<(double, List<string>)> { (c.Left, lines) });
                total += lines.Count * layout.LineSpacing + layout.RowGap;
            }
            layout.TotalHeight = total;
            return layout;
        }

        private static ContactLayout LayoutCenteredContacts(Canvas c, List<string> contacts, XFont font, double width)
        {
            var lineH = MeasureLineHeight(c.Gfx, font);
            var layout = new ContactLayout { SingleColumn = true, LineSpacing = lineH * 1.3, RowGap = 2 };
            const string separator = "   ·   ";
            var current = new StringBuilder();
            var rows = new List<List<string>>();
            foreach (var item in contacts)
            {
                var candidate = current.Length == 0 ? item : current + separator + item;
                if (current.Length > 0 && c.Gfx.MeasureString(candidate, font).Width > width)
                {
                    rows.Add(WrapText(c.Gfx, current.ToString(), font, width));
                    current.Clear();
                    current.Append(item);
                }
                else
                {
                    current.Clear();
                    current.Append(candidate);
                }
            }
            if (current.Length > 0) rows.Add(WrapText(c.Gfx, current.ToString(), font, width));
            double total = 0;
            foreach (var rowLines in rows)
            {
                layout.Rows.Add(new List<(double, List<string>)> { (c.Left, rowLines) });
                total += rowLines.Count * layout.LineSpacing + layout.RowGap;
            }
            layout.TotalHeight = total;
            return layout;
        }

        private static void DrawContactRows(Canvas c, ContactLayout layout, XFont font, double lineH, double left, double width, bool center,
            XBrush? brushOverride = null)
        {
            var brush = brushOverride ?? new XSolidBrush(c.MetaColor);
            foreach (var row in layout.Rows)
            {
                int maxLines = row.Count == 0 ? 0 : row.Max(cell => cell.Lines.Count);
                c.Ensure(maxLines * layout.LineSpacing + layout.RowGap);
                foreach (var (x, lines) in row)
                {
                    var y = c.Y;
                    foreach (var line in lines)
                    {
                        if (center)
                        {
                            var textWidth = c.Gfx.MeasureString(line, font).Width;
                            var alignedX = left + Math.Max(0, (width - textWidth) / 2);
                            c.Gfx.DrawString(line, font, brush, new XRect(alignedX, y, width, lineH), XStringFormats.TopLeft);
                        }
                        else
                        {
                            c.Gfx.DrawString(line, font, brush, new XRect(x, y, width, lineH), XStringFormats.TopLeft);
                        }
                        y += layout.LineSpacing;
                    }
                }
                c.Y += maxLines * layout.LineSpacing + layout.RowGap;
            }
        }

        // -----------------------------------------------------------------
        // Sections
        // -----------------------------------------------------------------

        private static List<MenuSection> EnabledSections(ResumeDocument resume) =>
            (resume.MenuSections ?? new List<MenuSection>())
                .Where(s => s.Enabled)
                .OrderBy(s => s.Order)
                .ToList();

        private static void RenderSections(Canvas c, ResumeDocument resume, Func<MenuSection, bool>? include = null,
            bool suppressFirstGap = false)
        {
            var sections = EnabledSections(resume);
            bool first = true;
            void Emit(string title, Action body)
            {
                DrawSection(c, title, body, first && suppressFirstGap);
                first = false;
            }

            foreach (var section in sections)
            {
                if (section.Id == "basic") continue;
                if (include != null && !include(section)) continue;
                var title = ResumeText.Text(section.Title);
                if (title.Length == 0) title = section.Id;
                switch (section.Id)
                {
                    case "skills":
                        {
                            var lines = ResumeText.ExtractLines(resume.SkillContent);
                            if (lines.Count > 0) Emit(title, () => DrawTextLines(c, lines, c.Left, c.ContentWidth));
                        }
                        break;
                    case "selfEvaluation":
                        {
                            var lines = ResumeText.ExtractLines(resume.SelfEvaluationContent);
                            if (lines.Count > 0) Emit(title, () => DrawTextLines(c, lines, c.Left, c.ContentWidth));
                        }
                        break;
                    case "experience":
                        if (resume.Experience.Any(e => e.Visible)) Emit(title, () => DrawExperience(c, resume));
                        break;
                    case "projects":
                        if (resume.Projects.Any(e => e.Visible)) Emit(title, () => DrawProjects(c, resume));
                        break;
                    case "education":
                        if (resume.Education.Any(e => e.Visible)) Emit(title, () => DrawEducation(c, resume));
                        break;
                    case "publications":
                        if (resume.Publications.Any(e => e.Visible && ResumeText.HasPublicationContent(e))) Emit(title, () => DrawPublications(c, resume));
                        break;
                    case "certificates":
                        // Embedded certificate images are omitted from the PDF.
                        break;
                    default:
                        if (resume.CustomData.TryGetValue(section.Id, out var items) && items.Any(i => i.Visible))
                            Emit(title, () => DrawCustom(c, items));
                        break;
                }
            }
        }

        private static void DrawSection(Canvas c, string title, Action drawBody, bool noGap = false)
        {
            var gap = noGap ? 0 : c.SectionGap;
            var timeline = c.TemplateId == "timeline" && !c.SidebarStyle;
            c.Ensure(gap + c.HeaderSize * 1.6 + c.BaseSize * 2);
            var pageBefore = c.Page;
            var titleGfx = c.Gfx;
            var gutterX = c.Left - 15.0;
            c.Y += gap;
            var sectionTop = c.Y;
            if (timeline)
            {
                // Dot next to the section title (drawn on the page where the section starts).
                titleGfx.DrawEllipse(new XSolidBrush(c.AccentColor), gutterX - 4.5, sectionTop + 9 - 4.5, 9, 9);
            }
            DrawSectionTitle(c, title);
            c.Y += c.ItemGap;
            drawBody();
            if (timeline)
            {
                // Vertical line spanning the section; continues on the next page when the section breaks.
                var pen = new XPen(c.AccentColor, 1.2);
                if (ReferenceEquals(c.Page, pageBefore))
                {
                    titleGfx.DrawLine(pen, gutterX, sectionTop + 2, gutterX, Math.Max(sectionTop + 10, c.Y - 2));
                }
                else
                {
                    titleGfx.DrawLine(pen, gutterX, sectionTop + 2, gutterX, c.PageHeight - c.MainBottom);
                    if (c.Y > c.MarginTop + 10)
                        c.Gfx.DrawLine(pen, gutterX, c.MarginTop, gutterX, c.Y - 2);
                }
            }
        }

        private static void DrawSectionTitle(Canvas c, string title)
        {
            var font = new XFont(c.FontName, c.HeaderSize, XFontStyle.Bold);
            double lineH = MeasureLineHeight(c.Gfx, font);
            var themeBrush = new XSolidBrush(c.Theme);
            var accentBrush = new XSolidBrush(c.AccentColor);
            var darkBrush = new XSolidBrush(c.TitleColor);
            var width = c.ContentWidth;

            if (c.SidebarStyle)
            {
                // Modern sidebar section heading: theme-contrast text with a subtle rule.
                c.Ensure(lineH + 8);
                var titleColor = ContrastText(c.Theme, c.TextColor);
                c.Gfx.DrawString(title, font, new XSolidBrush(titleColor), new XRect(c.Left, c.Y, width, lineH), XStringFormats.TopLeft);
                c.Y += lineH + 4;
                var lineColor = MixColor(titleColor, c.Theme, 0.28);
                c.Gfx.DrawLine(new XPen(lineColor, 0.7), c.Left, c.Y, c.Right, c.Y);
                c.Y += 4;
                return;
            }

            switch (c.TemplateId)
            {
                case "elegant":
                    {
                        c.Ensure(lineH * 1.3);
                        var textWidth = c.Gfx.MeasureString(title, font).Width;
                        var x = c.Left + (width - textWidth) / 2;
                        c.Gfx.DrawString(title, font, accentBrush, new XRect(x, c.Y, textWidth + 4, lineH), XStringFormats.TopLeft);
                        var pen = new XPen(c.AccentColor, 0.6);
                        var midY = c.Y + lineH * 0.55;
                        var gap = 10;
                        if (x - gap - c.Left > 8) c.Gfx.DrawLine(pen, c.Left, midY, x - gap, midY);
                        if (c.Right - (x + textWidth + gap) > 8) c.Gfx.DrawLine(pen, x + textWidth + gap, midY, c.Right, midY);
                        c.Y += lineH * 1.35;
                    }
                    break;
                case "creative":
                    {
                        c.Ensure(lineH + 8);
                        var textWidth = c.Gfx.MeasureString(title, font).Width;
                        var boxWidth = Math.Min(width, textWidth + 16);
                        c.Gfx.DrawRectangle(themeBrush, c.Left, c.Y, boxWidth, lineH + 5);
                        var boxText = new XSolidBrush(ContrastText(c.Theme, c.TextColor));
                        c.Gfx.DrawString(title, font, boxText, new XRect(c.Left + 8, c.Y + 2, boxWidth - 12, lineH), XStringFormats.TopLeft);
                        c.Y += lineH + 7;
                    }
                    break;
                case "left-right":
                    {
                        c.Ensure(lineH + 6);
                        var boxWidth = width;
                        var softColor = XColor.FromArgb(22, c.Theme.R, c.Theme.G, c.Theme.B);
                        c.Gfx.DrawRectangle(new XSolidBrush(softColor), c.Left, c.Y, boxWidth, lineH + 4);
                        c.Gfx.DrawRectangle(accentBrush, c.Left, c.Y, 2.4, lineH + 4);
                        c.Gfx.DrawString(title, font, accentBrush, new XRect(c.Left + 10, c.Y + 2, boxWidth - 14, lineH), XStringFormats.TopLeft);
                        c.Y += lineH + 6;
                    }
                    break;
                case "swiss":
                    {
                        c.Ensure(lineH + 10);
                        c.Gfx.DrawRectangle(accentBrush, c.Left, c.Y + 1, 3.6, lineH);
                        c.Gfx.DrawString(title.ToUpperInvariant(), font, darkBrush, new XRect(c.Left + 9, c.Y, width - 10, lineH), XStringFormats.TopLeft);
                        c.Y += lineH + 3;
                        c.Gfx.DrawLine(new XPen(XColor.FromArgb(210, 214, 222), 0.5), c.Left, c.Y, c.Right, c.Y);
                        c.Y += 4;
                    }
                    break;
                case "minimalist":
                    {
                        c.Ensure(lineH + 4);
                        c.Gfx.DrawString(title, font, accentBrush, new XRect(c.Left, c.Y, width, lineH), XStringFormats.TopLeft);
                        c.Y += lineH + 2;
                    }
                    break;
                case "editorial":
                    {
                        c.Ensure(lineH + 4);
                        var edFont = new XFont(c.FontName, Math.Max(9, c.HeaderSize * 0.92), XFontStyle.Bold);
                        var edLineH = MeasureLineHeight(c.Gfx, edFont);
                        c.Gfx.DrawString(title.ToUpperInvariant(), edFont, accentBrush, new XRect(c.Left, c.Y, width, edLineH), XStringFormats.TopLeft);
                        c.Y += edLineH + 2;
                    }
                    break;
                case "timeline":
                    {
                        c.Ensure(lineH + 4);
                        c.Gfx.DrawString(title, font, accentBrush, new XRect(c.Left, c.Y, width, lineH), XStringFormats.TopLeft);
                        c.Y += lineH + 2;
                    }
                    break;
                default:
                    {
                        c.Ensure(lineH + 6);
                        c.Gfx.DrawString(title, font, accentBrush, new XRect(c.Left, c.Y, width, lineH), XStringFormats.TopLeft);
                        c.Y += lineH + 1;
                        c.Gfx.DrawLine(new XPen(c.AccentColor, 0.9), c.Left, c.Y + 1, c.Right, c.Y + 1);
                        c.Y += 4;
                    }
                    break;
            }
        }

        private static void DrawExperience(Canvas c, ResumeDocument resume)
        {
            bool first = true;
            foreach (var item in resume.Experience.Where(e => e.Visible))
            {
                if (!first) c.Y += c.ItemGap;
                first = false;
                DrawEntryHeader(c, ResumeText.Text(item.Company), ResumeText.Text(item.Position), FormatDateRangeOrDate(c, item.Date));
                DrawHtmlLines(c, item.Details, c.Left, c.ContentWidth);
            }
        }

        private static void DrawProjects(Canvas c, ResumeDocument resume)
        {
            bool first = true;
            foreach (var item in resume.Projects.Where(e => e.Visible))
            {
                if (!first) c.Y += c.ItemGap;
                first = false;
                DrawEntryHeader(c, ResumeText.Text(item.Name), ResumeText.Text(item.Role), FormatDateRangeOrDate(c, item.Date));
                DrawHtmlLines(c, item.Description, c.Left, c.ContentWidth);
                var href = ResumeText.GetProjectLinkHref(item.Link);
                if (href != null)
                {
                    var customLabel = ResumeText.Text(item.LinkLabel);
                    var label = customLabel.Length > 0 ? customLabel : href;
                    var font = new XFont(c.FontName, Math.Max(7.5, c.BaseSize * 0.85), XFontStyle.Regular);
                    var lineH = MeasureLineHeight(c.Gfx, font);
                    var spacing = lineH * 1.2;
                    foreach (var line in WrapText(c.Gfx, label, font, c.ContentWidth - 12))
                    {
                        c.Ensure(spacing);
                        c.Gfx.DrawString(line, font, new XSolidBrush(c.MetaColor), new XRect(c.Left + 12, c.Y, c.ContentWidth - 12, lineH), XStringFormats.TopLeft);
                        c.Y += spacing;
                    }
                }
            }
        }

        private static void DrawEducation(Canvas c, ResumeDocument resume)
        {
            bool first = true;
            foreach (var item in resume.Education.Where(e => e.Visible))
            {
                if (!first) c.Y += c.ItemGap;
                first = false;
                var title = ResumeText.Text(item.School);
                var subtitle = ResumeText.Text(item.Major);
                var metaParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(item.Degree)) metaParts.Add(ResumeText.Text(item.Degree));
                var duration = ResumeText.FormatDateRange(item.StartDate, item.EndDate, c.Locale, c.Settings.DateFormat);
                if (duration.Length > 0) metaParts.Add(duration);
                if (!string.IsNullOrWhiteSpace(item.Gpa)) metaParts.Add("GPA: " + ResumeText.Text(item.Gpa));
                DrawEntryHeader(c, title, subtitle, string.Join(" · ", metaParts));
                DrawHtmlLines(c, item.Description, c.Left, c.ContentWidth);
            }
        }

        private static void DrawPublications(Canvas c, ResumeDocument resume)
        {
            bool first = true;
            foreach (var item in resume.Publications.Where(p => p.Visible && ResumeText.HasPublicationContent(p)))
            {
                if (!first) c.Y += c.ItemGap;
                first = false;
                var title = ResumeText.Text(item.Title);
                var titleFont = new XFont(c.FontName, c.SubheaderSize, XFontStyle.Bold);
                var titleLineH = MeasureLineHeight(c.Gfx, titleFont);
                var titleSpacing = titleLineH * c.LineSpacingFactor;
                if (title.Length > 0)
                {
                    c.Ensure(titleSpacing * 2);
                    foreach (var line in WrapText(c.Gfx, title, titleFont, c.ContentWidth))
                    {
                        c.Ensure(titleSpacing);
                        c.Gfx.DrawString(line, titleFont, new XSolidBrush(c.TitleColor), new XRect(c.Left, c.Y, c.ContentWidth, titleLineH), XStringFormats.TopLeft);
                        c.Y += titleSpacing;
                    }
                }
                var authors = ResumeText.GetPublicationAuthors(item.Authors, item.HighlightedAuthor);
                var smallFont = new XFont(c.FontName, Math.Max(7.8, c.BaseSize * 0.9), XFontStyle.Regular);
                var smallLineH = MeasureLineHeight(c.Gfx, smallFont);
                var smallSpacing = smallLineH * 1.2;
                if (authors.Count > 0)
                {
                    var delimiter = ResumeText.GetAuthorDelimiter(item.Authors);
                    var authorText = string.Join(delimiter, authors.Select(a => a.Name));
                    foreach (var line in WrapText(c.Gfx, authorText, smallFont, c.ContentWidth - 12))
                    {
                        c.Ensure(smallSpacing);
                        c.Gfx.DrawString(line, smallFont, new XSolidBrush(c.MetaColor), new XRect(c.Left + 12, c.Y, c.ContentWidth - 12, smallLineH), XStringFormats.TopLeft);
                        c.Y += smallSpacing;
                    }
                }
                var metaParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(item.Venue)) metaParts.Add(ResumeText.Text(item.Venue));
                var date = FormatDateRangeOrDate(c, item.Date);
                if (date.Length > 0) metaParts.Add(date);
                var status = ResumeText.GetPublicationStatusLabel(item.Status, c.Locale);
                if (status.Length > 0) metaParts.Add(status);
                if (metaParts.Count > 0)
                {
                    foreach (var line in WrapText(c.Gfx, string.Join(" · ", metaParts), smallFont, c.ContentWidth - 12))
                    {
                        c.Ensure(smallSpacing);
                        c.Gfx.DrawString(line, smallFont, new XSolidBrush(c.MetaColor), new XRect(c.Left + 12, c.Y, c.ContentWidth - 12, smallLineH), XStringFormats.TopLeft);
                        c.Y += smallSpacing;
                    }
                }
                var href = ResumeText.GetPublicationLink(item.Link);
                if (href != null)
                {
                    foreach (var line in WrapText(c.Gfx, href, smallFont, c.ContentWidth - 12))
                    {
                        c.Ensure(smallSpacing);
                        c.Gfx.DrawString(line, smallFont, new XSolidBrush(c.AccentColor), new XRect(c.Left + 12, c.Y, c.ContentWidth - 12, smallLineH), XStringFormats.TopLeft);
                        c.Y += smallSpacing;
                    }
                }
                DrawHtmlLines(c, item.Description, c.Left, c.ContentWidth);
            }
        }

        private static void DrawCustom(Canvas c, List<CustomItem> items)
        {
            bool first = true;
            int index = 0;
            foreach (var item in items.Where(i => i.Visible))
            {
                index++;
                if (!first) c.Y += c.ItemGap;
                first = false;
                var title = ResumeText.Text(item.Title);
                if (title.Length == 0) title = ResumeText.Text(item.Subtitle);
                if (title.Length == 0) title = ResumeOperations.IsEnglish(c.Locale) ? $"Item {index}" : $"条目 {index}";
                var subtitle = ResumeText.Text(item.Subtitle);
                if (subtitle == title) subtitle = "";
                var metaParts = new List<string>();
                if (subtitle.Length > 0) metaParts.Add(subtitle);
                var date = FormatDateRangeOrDate(c, item.DateRange);
                if (date.Length > 0) metaParts.Add(date);
                DrawEntryHeader(c, title, "", string.Join(" · ", metaParts));
                DrawHtmlLines(c, item.Description, c.Left, c.ContentWidth);
            }
        }

        private static string FormatDateRangeOrDate(Canvas c, string? value)
        {
            var raw = ResumeText.Text(value);
            if (raw.Length == 0) return "";
            return ResumeText.FormatDateString(raw, c.Locale, c.Settings.DateFormat);
        }

        private static void DrawEntryHeader(Canvas c, string title, string subtitle, string meta)
        {
            var titleFont = new XFont(c.FontName, c.SubheaderSize, XFontStyle.Bold);
            var titleLineH = MeasureLineHeight(c.Gfx, titleFont);
            var spacing = titleLineH * c.LineSpacingFactor;
            var metaFont = new XFont(c.FontName, Math.Max(8, c.BaseSize * 0.88), XFontStyle.Regular);
            var metaLineH = MeasureLineHeight(c.Gfx, metaFont);
            var metaSpacing = metaLineH * 1.25;

            var metaWidth = string.IsNullOrEmpty(meta) ? 0 : c.Gfx.MeasureString(meta, metaFont).Width;
            var metaReserve = metaWidth > 0 ? Math.Min(metaWidth + 10, c.ContentWidth * 0.48) : 0;
            var leftWidth = Math.Max(40, c.ContentWidth - metaReserve);

            c.Ensure(spacing * 2);
            var startY = c.Y;

            // Meta on the top-right, wrapping if needed
            double metaHeight = 0;
            if (!string.IsNullOrEmpty(meta))
            {
                var metaLines = WrapText(c.Gfx, meta, metaFont, Math.Max(60, metaReserve - 4));
                metaHeight = metaLines.Count * metaSpacing;
                var y = startY;
                foreach (var line in metaLines)
                {
                    var w = c.Gfx.MeasureString(line, metaFont).Width;
                    c.Gfx.DrawString(line, metaFont, new XSolidBrush(c.MetaColor),
                        new XRect(c.Right - w, y, w + 2, metaLineH), XStringFormats.TopLeft);
                    y += metaSpacing;
                }
            }

            // Title (and subtitle, inline when it fits)
            if (title.Length > 0)
            {
                var lines = WrapText(c.Gfx, title, titleFont, leftWidth);
                foreach (var line in lines)
                {
                    c.Ensure(spacing);
                    c.Gfx.DrawString(line, titleFont, new XSolidBrush(c.TitleColor), new XRect(c.Left, c.Y, leftWidth, titleLineH), XStringFormats.TopLeft);
                    c.Y += spacing;
                }
            }

            if (subtitle.Length > 0)
            {
                var subtitleFont = new XFont(c.FontName, Math.Max(8.5, c.SubheaderSize * 0.92), XFontStyle.Regular);
                var subtitleLineH = MeasureLineHeight(c.Gfx, subtitleFont);
                var subtitleSpacing = subtitleLineH * 1.25;
                // Inline subtitle on the first title line if there is room
                if (title.Length > 0)
                {
                    var titleWidth = c.Gfx.MeasureString(WrapText(c.Gfx, title, titleFont, leftWidth).FirstOrDefault() ?? "", titleFont).Width;
                    var subW = c.Gfx.MeasureString(subtitle, subtitleFont).Width;
                    if (titleWidth + 10 + subW <= leftWidth)
                    {
                        c.Gfx.DrawString(subtitle, subtitleFont, new XSolidBrush(c.MetaColor),
                            new XRect(c.Left + titleWidth + 10, startY + (titleLineH - subtitleLineH) * 0.4, subW + 4, subtitleLineH), XStringFormats.TopLeft);
                        // Keep following content below the right-aligned meta block when it wraps.
                        c.Y = Math.Max(c.Y, startY + metaHeight);
                        return;
                    }
                }
                foreach (var line in WrapText(c.Gfx, subtitle, subtitleFont, c.ContentWidth))
                {
                    c.Ensure(subtitleSpacing);
                    c.Gfx.DrawString(line, subtitleFont, new XSolidBrush(c.MetaColor), new XRect(c.Left, c.Y, c.ContentWidth, subtitleLineH), XStringFormats.TopLeft);
                    c.Y += subtitleSpacing;
                }
            }
            c.Y = Math.Max(c.Y, startY + metaHeight);
        }

        private static void DrawTextLines(Canvas c, List<ResumeTextLine> lines, double x, double width)
        {
            var font = new XFont(c.FontName, c.BaseSize, XFontStyle.Regular);
            double lineH = MeasureLineHeight(c.Gfx, font);
            double spacing = lineH * c.LineSpacingFactor;
            var brush = new XSolidBrush(c.TitleColor);

            foreach (var item in lines)
            {
                var isBullet = item.Bullet || item.OrderNumber > 0;
                var prefix = item.OrderNumber > 0 ? $"{item.OrderNumber}. " : (item.Bullet ? "• " : "");
                var indent = isBullet ? 11.0 : 0.0;
                var textLines = WrapText(c.Gfx, item.Text, font, width - indent);
                if (textLines.Count == 0) continue;
                for (int i = 0; i < textLines.Count; i++)
                {
                    c.Ensure(spacing);
                    if (i == 0 && prefix.Length > 0)
                        c.Gfx.DrawString(prefix, font, brush, new XRect(x + 1, c.Y, indent + 2, lineH), XStringFormats.TopLeft);
                    c.Gfx.DrawString(textLines[i], font, brush, new XRect(x + indent, c.Y, width - indent, lineH), XStringFormats.TopLeft);
                    c.Y += spacing;
                }
                if (!isBullet) c.Y += 1;
            }
        }

        private static void DrawHtmlLines(Canvas c, string? html, double x, double width)
        {
            var value = ResumeText.Text(html);
            if (value.Length == 0) return;
            var lines = ResumeText.ExtractLines(value);
            if (lines.Count == 0) return;
            c.Y += 1;
            DrawTextLines(c, lines, x, width);
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        /// <summary>
        /// Chooses a PDF font face based on the resume's font setting. CJK-capable system fonts
        /// are used for Chinese resumes; Latin-only faces fall back to SimSun when mixed with CJK.
        /// </summary>
        private static string ChoosePdfFont(ResumeDocument resume, GlobalSettings settings, string templateId)
        {
            var stack = (settings.FontFamily ?? "").Trim().ToLowerInvariant();
            var hasCjk = Regex.IsMatch(ResumeJson.Serialize(resume), @"[\u4e00-\u9fff]");
            bool Has(params string[] keys) => keys.Any(k => stack.Contains(k, StringComparison.OrdinalIgnoreCase));

            if (stack.Length > 0)
            {
                if (Has("kaiti", "楷体")) return "Resume-Kai";
                if (Has("fangsong", "仿宋")) return "Resume-Fang";
                if (Has("simhei", "黑体")) return "Resume-Hei";
                if (Has("simsun", "songti", "宋体", "noto serif")) return "SimSun";
                if (Has("consolas", "monospace")) return hasCjk ? "Resume-Deng" : "Resume-Consolas";
                if (Has("georgia")) return hasCjk ? "SimSun" : "Resume-Georgia";
                if (Has("times new roman", "times")) return hasCjk ? "SimSun" : "Resume-Times";
                if (Has("arial", "helvetica")) return hasCjk ? "Resume-Deng" : "Resume-Arial";
                if (Has("yahei", "pingfang", "noto sans", "source han", "思源", "微软雅黑", "苹方", "segoe", "inter"))
                    return "Resume-Deng";
            }

            if (templateId == "editorial") return hasCjk ? "SimSun" : "Resume-Georgia";
            return hasCjk ? "Resume-Deng" : "Resume-Segoe";
        }

        /// <summary>Picks white or the given dark colour whichever reads better on the background.</summary>
        private static XColor ContrastText(XColor background, XColor dark)
        {
            var luminance = (0.299 * background.R + 0.587 * background.G + 0.114 * background.B) / 255.0;
            return luminance > 0.68 ? dark : XColors.White;
        }

        /// <summary>Keeps the theme colour for headings/accents readable on white: very light theme
        /// colours are darkened towards the text colour.</summary>
        private static XColor ReadableAccent(XColor theme, XColor text)
        {
            var luminance = (0.299 * theme.R + 0.587 * theme.G + 0.114 * theme.B) / 255.0;
            return luminance > 0.72 ? MixColor(theme, text, 0.45) : theme;
        }

        /// <summary>Mixes <paramref name="foreground"/> over <paramref name="background"/> by the given amount (0..1).</summary>
        private static XColor MixColor(XColor foreground, XColor background, double foregroundAmount)
        {
            foregroundAmount = Math.Clamp(foregroundAmount, 0, 1);
            return XColor.FromArgb(
                (int)Math.Round(foreground.R * foregroundAmount + background.R * (1 - foregroundAmount)),
                (int)Math.Round(foreground.G * foregroundAmount + background.G * (1 - foregroundAmount)),
                (int)Math.Round(foreground.B * foregroundAmount + background.B * (1 - foregroundAmount)));
        }

        /// <summary>Creates an in-memory scratch page sharing the canvas style, used to measure
        /// template elements (creative header band, modern sidebar) before painting them.</summary>
        private static Canvas CreateScratch(Canvas source)
        {
            var doc = new PdfDocument();
            var page = doc.AddPage();
            SetPageSize(page, source.PageSize);
            var scratch = source.CloneFor(doc, page);
            scratch.MaxPages = 0;
            return scratch;
        }

        /// <summary>Draws the photo, clipping it to the configured rounded/circular shape.</summary>
        private static void DrawPhoto(Canvas c, XImage image, double x, double y, double w, double h, double radius)
        {
            if (radius <= 0.1)
            {
                c.Gfx.DrawImage(image, x, y, w, h);
                return;
            }
            radius = Math.Min(radius, Math.Min(w, h) / 2);
            var state = c.Gfx.Save();
            var path = new XGraphicsPath();
            path.AddRoundedRectangle(x, y, w, h, radius, radius);
            c.Gfx.IntersectClip(path);
            c.Gfx.DrawImage(image, x, y, w, h);
            c.Gfx.Restore(state);
        }

        private static XColor ParseColor(string? value, XColor fallback)
        {
            var hex = (value ?? "").Trim().TrimStart('#');
            if (hex.Length == 3) hex = string.Concat(hex.Select(ch => new string(ch, 2)));
            if (hex.Length >= 6 && int.TryParse(hex[..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
                return XColor.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
            return fallback;
        }

        private static byte[]? TryDecodeDataImage(string? photo)
        {
            if (string.IsNullOrWhiteSpace(photo)) return null;
            var comma = photo.IndexOf(',');
            if (comma < 0) return null;
            var header = photo[..comma];
            if (!header.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return null;
            try { return Convert.FromBase64String(photo[(comma + 1)..]); } catch { return null; }
        }

        private static double MeasureLineHeight(XGraphics gfx, XFont font) =>
            gfx.MeasureString("A\u4e00g", font).Height;

        private static void DrawAligned(Canvas c, string line, XFont font, XBrush brush, double x, double width, double lineSpacing, bool center)
        {
            if (center)
            {
                var w = c.Gfx.MeasureString(line, font).Width;
                var ax = x + Math.Max(0, (width - w) / 2);
                c.Gfx.DrawString(line, font, brush, new XRect(ax, c.Y, w + 2, lineSpacing), XStringFormats.TopLeft);
            }
            else
            {
                c.Gfx.DrawString(line, font, brush, new XRect(x, c.Y, width, lineSpacing), XStringFormats.TopLeft);
            }
            c.Y += lineSpacing;
        }

        private static bool IsAsciiWordChar(char ch) =>
            (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_' || ch == '-' || ch == '.';

        /// <summary>Word/character-aware wrapping that works for CJK and Latin text.</summary>
        private static List<string> WrapText(XGraphics gfx, string text, XFont font, double maxWidth)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(text)) return result;
            maxWidth = Math.Max(12, maxWidth);
            var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            foreach (var paragraph in normalized.Split('\n'))
            {
                if (paragraph.Length == 0)
                {
                    result.Add("");
                    continue;
                }
                var sb = new StringBuilder();
                foreach (var ch in paragraph)
                {
                    if (sb.Length == 0 && char.IsWhiteSpace(ch)) continue;
                    var candidate = sb.ToString() + ch;
                    if (sb.Length > 0 && gfx.MeasureString(candidate, font).Width > maxWidth)
                    {
                        var line = sb.ToString();
                        int breakAt = -1;
                        if (IsAsciiWordChar(ch)) breakAt = line.LastIndexOf(' ');
                        if (breakAt > 0)
                        {
                            result.Add(line[..breakAt].TrimEnd());
                            sb.Clear();
                            sb.Append(line[(breakAt + 1)..]);
                            if (!char.IsWhiteSpace(ch)) sb.Append(ch);
                        }
                        else
                        {
                            result.Add(line.TrimEnd());
                            sb.Clear();
                            if (!char.IsWhiteSpace(ch)) sb.Append(ch);
                        }
                    }
                    else
                    {
                        sb.Append(ch);
                    }
                }
                if (sb.Length > 0) result.Add(sb.ToString().TrimEnd());
                if (result.Count > 0 && result[^1].Length == 0 && result.Count > 1) result.RemoveAt(result.Count - 1);
            }
            return result;
        }

        private static void SetPageSize(PdfPage page, string pageSize)
        {
            switch ((pageSize ?? "A4").ToLowerInvariant())
            {
                case "a3": page.Size = PageSize.A3; break;
                case "a4": page.Size = PageSize.A4; break;
                case "a5": page.Size = PageSize.A5; break;
                case "letter": page.Size = PageSize.Letter; break;
                case "legal": page.Size = PageSize.Legal; break;
                default: page.Size = PageSize.A4; break;
            }
        }
    }
}
