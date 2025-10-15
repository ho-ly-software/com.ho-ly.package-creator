using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor.PackageManager;
using UnityEngine;

namespace HoLy.PackageCreator.Editor
{
    /// <summary>
    /// Validates user inputs for creating Unity packages according to Unity/UPM conventions.
    /// </summary>
    public static class PackageValidator
    {
        // Reverse DNS with lowercase letters, digits, hyphens and dots. At least 2 segments, starting with com|org|io etc.
        static readonly Regex NameRegex = new Regex(
            "^[a-z](?:[a-z0-9-]*)(?:\\.[a-z](?:[a-z0-9-]*))+$",
            RegexOptions.Compiled
        );

        // SemVer MAJOR.MINOR.PATCH (pre-release/build are not supported by this tool)
        static readonly Regex SemVerRegex = new Regex(
            @"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$",
            RegexOptions.Compiled
        );

        /// <summary>
        /// Validates the provided options according to UPM conventions used by this package.
        /// Also validates that configured sample path names and display names are unique.
        /// </summary>
        /// <param name="packageConfig">Generation options to validate.</param>
        /// <returns>A <see cref="ValidationResult"/> with any informational, warning, or error messages.</returns>
        public static ValidationResult Validate(PackageGenerator.PackageConfig packageConfig)
        {
            var result = new ValidationResult();
            if (packageConfig == null)
            {
                result.AddError("options", "Options object is required");
                return result;
            }

            var name = packageConfig.Name;
            var displayName = packageConfig.DisplayName;
            var version = packageConfig.Version;
            var description = packageConfig.Description;

            if (string.IsNullOrWhiteSpace(name) || !NameRegex.IsMatch(name))
            {
                result.AddError("name",
                    "Package name must follow reverse domain notation, lowercase, e.g., com.company.product");
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                result.AddWarning("displayName", "Display Name is recommended");
            }

            if (string.IsNullOrWhiteSpace(version) || !SemVerRegex.IsMatch(version))
            {
                result.AddError("version", "Version must follow semantic versioning MAJOR.MINOR.PATCH");
            }

            if (string.IsNullOrWhiteSpace(description))
            {
                result.AddInfo("description", "Description is recommended, but optional");
            }

            // Validate samples uniqueness (by normalized path and display name)
            if (packageConfig.Samples != null && packageConfig.Samples.Length > 0)
            {
                var pathSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var nameSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < packageConfig.Samples.Length; i++)
                {
                    var s = packageConfig.Samples[i] ?? new PackageGenerator.SampleOption();
                    var pathName = string.IsNullOrWhiteSpace(s.Path) ? "Sample" : s.Path.Trim();
                    var dispName = string.IsNullOrWhiteSpace(s.DisplayName) ? pathName : s.DisplayName.Trim();

                    if (!pathSet.Add(pathName))
                    {
                        result.AddError("samples.path", $"Duplicate sample path name: '{pathName}'");
                    }

                    if (!nameSet.Add(dispName))
                    {
                        result.AddError("samples.displayName", $"Duplicate sample display name: '{dispName}'");
                    }
                }
            }

            return result;
        }
    }
}

namespace HoLy.PackageCreator.Editor
{
    /// <summary>
    /// Represents a single validation message with level, field, and text.
    /// </summary>
    public struct ValidationMessage
    {
        /// <summary>
        /// Creates a new <see cref="ValidationMessage"/>.
        /// </summary>
        /// <param name="level">Severity level.</param>
        /// <param name="field">Associated field name (e.g., "name", "version").</param>
        /// <param name="message">Message text.</param>
        public ValidationMessage(LogLevel level, string field, string message = "")
        {
            Level = level;
            Field = field;
            Message = message;
        }

        /// <summary>
        /// Severity level of the message.
        /// </summary>
        public readonly LogLevel Level;

        /// <summary>
        /// The related field name.
        /// </summary>
        public string Field;

        /// <summary>
        /// The message text.
        /// </summary>
        public string Message;
    }

    /// <summary>
    /// Collects validation messages and exposes convenience helpers.
    /// </summary>
    public class ValidationResult
    {
        /// <summary>
        /// True if no error-level messages are present.
        /// </summary>
        public bool IsValid => _messages.All(m => m.Level != LogLevel.Error);

        private readonly List<ValidationMessage> _messages = new();

        /// <summary>
        /// All accumulated messages.
        /// </summary>
        public IReadOnlyList<ValidationMessage> Messages => _messages;

        /// <summary>
        /// Adds an error message for the given field.
        /// </summary>
        public void AddError(string field, string message)
        {
            _messages.Add(new ValidationMessage(LogLevel.Error, field, message));
        }

        /// <summary>
        /// Adds an informational message for the given field.
        /// </summary>
        public void AddInfo(string field, string message)
        {
            _messages.Add(new ValidationMessage(LogLevel.Info, field, message));
        }

        /// <summary>
        /// Adds a warning message for the given field.
        /// </summary>
        public void AddWarning(string field, string message)
        {
            _messages.Add(new ValidationMessage(LogLevel.Warn, field, message));
        }

        /// <summary>
        /// Logs all messages to the Unity Console using the appropriate log level.
        /// </summary>
        public void Log()
        {
            foreach (var message in Messages)
            {
                switch (message.Level)
                {
                    case LogLevel.Error:
                        Debug.LogError($"[{message.Level}] {message.Field}: {message.Message}");
                        break;
                    case LogLevel.Warn:
                        Debug.LogWarning($"[{message.Level}] {message.Field}: {message.Message}");
                        break;
                    case LogLevel.Info:
                        Debug.Log($"[{message.Level}] {message.Field}: {message.Message}");
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }
        }
    }
}