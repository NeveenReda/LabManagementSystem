using System;
using System.Text.RegularExpressions;

namespace LabManagementSystem.Common
{
    public static class ParameterValidationHelper
    {
        // Matches any Arabic Unicode character block:
        // Arabic (0600-06FF), Arabic Supplement (0750-077F), Arabic Extended-A (08A0-08FF),
        // Arabic Presentation Forms-A (FB50-FDFF), Arabic Presentation Forms-B (FE70-FEFF)
        private static readonly Regex ArabicCharRegex = new Regex(
            @"[\u0600-\u06FF\u0750-\u077F\u08A0-\u08FF\uFB50-\uFDFF\uFE70-\uFEFF]",
            RegexOptions.Compiled);

        private static readonly Regex HasLatinOrDigitRegex = new Regex(
            @"[A-Za-z0-9]",
            RegexOptions.Compiled);

        public static bool ContainsArabic(string? text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            return ArabicCharRegex.IsMatch(text);
        }

        public static (bool IsValid, string? ErrorMessage) ValidateEnglishParameterFields(
            string? name,
            string? unit,
            string? normalText,
            bool isNumeric)
        {
            string cleanName = (name ?? "").Trim();
            string cleanUnit = (unit ?? "").Trim();
            string cleanNormalText = (normalText ?? "").Trim();

            if (string.IsNullOrWhiteSpace(cleanName))
            {
                return (false, "Parameter Name is required and must be entered in English.\nاسم الباراميتر مطلوب ويجب إدخاله باللغة الإنجليزية.");
            }

            if (ContainsArabic(cleanName))
            {
                return (false, "Parameter Name must be entered in English only (Arabic characters are not allowed).\nاسم الباراميتر يجب أن يُكتب باللغة الإنجليزية فقط ولا يُسمح بالحروف العربية.");
            }

            if (!HasLatinOrDigitRegex.IsMatch(cleanName))
            {
                return (false, "Parameter Name must contain valid English letters or numbers.\nاسم الباراميتر يجب أن يحتوي على حروف إنجليزية أو أرقام صالحة.");
            }

            if (!string.IsNullOrEmpty(cleanUnit) && ContainsArabic(cleanUnit))
            {
                return (false, "Unit must be entered in English/scientific notation only (Arabic characters are not allowed).\nوحدة القياس (Unit) يجب أن تُكتب بالرموز الإنجليزية والعلمية فقط بدون حروف عربية.");
            }

            if (!isNumeric && !string.IsNullOrEmpty(cleanNormalText) && ContainsArabic(cleanNormalText))
            {
                return (false, "Reference Range (Normal Text) must be entered in English only (Arabic characters are not allowed).\nالمعدل الطبيعي النصي (Reference Range) يجب أن يُكتب باللغة الإنجليزية فقط بدون حروف عربية.");
            }

            return (true, null);
        }
    }
}
