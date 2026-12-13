using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace S3bthalkServiceLayer.Helpers
{
    public static class StringExtensions
    {
        // Keeps the current value when the incoming string is blank (for NOT NULL columns).
        public static string IfNotEmpty(this string? value, string currentValue) =>
            string.IsNullOrWhiteSpace(value) ? currentValue : value.Trim();

        // Same rule for nullable database columns: an omitted value stays NULL.
        public static string? IfNotEmptyOrNull(this string? value, string? currentValue) =>
            string.IsNullOrWhiteSpace(value) ? currentValue : value.Trim();
    }
}
