using System.Linq;

namespace TaskFlowClient
{
    public static class PhoneNormalizer
    {
        /// <summary>Приводит «8 (916) 123-45-67», «89161234567» и т. п. к +79161234567.
        /// Внутренние номера (1XXX) проходят без изменений.</summary>
        public static string? Normalize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var d = new string(raw.Where(char.IsDigit).ToArray());

            // внутренний номер Asterisk
            if (d.Length == 4 && d.StartsWith("1")) return d;

            // 8 + 10 цифр -> 7 + 10 цифр
            if (d.Length == 11 && d.StartsWith("8")) d = "7" + d.Substring(1);

            // мобильный без кода страны: 9XXXXXXXXX
            if (d.Length == 10 && d.StartsWith("9")) d = "7" + d;

            // 7XXXXXXXXXX -> +7...
            if (d.Length == 11 && d.StartsWith("7")) return "+" + d;

            // городские 6-7 цифр и прочее — отдаём как есть, разберётся провайдер
            return d.Length >= 3 ? d : null;
        }

        /// <summary>true, если номер внешним (нужен транк), а не внутренним.</summary>
        public static bool IsExternal(string normalized) =>
            normalized != null && normalized.StartsWith("+");
    }
}
