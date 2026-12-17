using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Aurora.App.Services
{
    public enum ToolRiskLevel
    {
        None = 0,
        Low = 1,
        Medium = 2,
        High = 3
    }

    public enum ActionGrantScope
    {
        None = 0,
        OneTime = 1,
        Session = 2,
        Persistent = 3
    }

    public static class ActionApprovalCenter
    {
        private static readonly Dictionary<string, ToolRiskLevel> RiskLevels = new(StringComparer.OrdinalIgnoreCase)
        {
            [WebSearchClient.OpenBrowserTool] = ToolRiskLevel.Medium,
            ["windows_app_action"] = ToolRiskLevel.High,
            ["windows_launch_application"] = ToolRiskLevel.Medium,
            ["windows_open_path"] = ToolRiskLevel.Low,
            ["windows_write_file"] = ToolRiskLevel.Medium,
            ["windows_set_clipboard"] = ToolRiskLevel.Medium,
            ["windows_run_command"] = ToolRiskLevel.High,
            ["windows_run_powershell"] = ToolRiskLevel.High,
            ["windows_run_cmd"] = ToolRiskLevel.High,
            ["windows_power_control"] = ToolRiskLevel.High,
            ["windows_wifi_toggle"] = ToolRiskLevel.High,
            ["windows_bluetooth_toggle"] = ToolRiskLevel.High,
            ["windows_network_toggle"] = ToolRiskLevel.High,
            ["camera_capture_photo"] = ToolRiskLevel.Medium,
            ["camera_start_preview"] = ToolRiskLevel.Low,
            ["mcp_call_tool"] = ToolRiskLevel.High,
            ["email_send"] = ToolRiskLevel.High,
            ["email_read"] = ToolRiskLevel.Low,
            ["email_list_inbox"] = ToolRiskLevel.Low
        };

        private static readonly HashSet<string> SessionGrantedTools = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> OneTimeGrantedTools = new(StringComparer.OrdinalIgnoreCase);
        private static readonly object GrantSync = new();

        public static ToolRiskLevel GetRiskLevel(string toolName)
        {
            if (string.IsNullOrWhiteSpace(toolName)) return ToolRiskLevel.None;
            return RiskLevels.TryGetValue(toolName, out var riskLevel) ? riskLevel : ToolRiskLevel.None;
        }

        public static string NormalizeApprovalMode(string? mode)
        {
            var normalized = (mode ?? "AskForRisky").Trim();

            if (string.Equals(normalized, "AlwaysAsk", StringComparison.OrdinalIgnoreCase)) return "AlwaysAsk";
            if (string.Equals(normalized, "AllowTrusted", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "TrustedOnly", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "TrustTools", StringComparison.OrdinalIgnoreCase)) return "AllowTrusted";
            return "AskForRisky";
        }

        public static bool IsTrustedTool(string toolName, AppSettings? settings = null)
        {
            var currentSettings = settings ?? App.Settings ?? new AppSettings();
            if (string.IsNullOrWhiteSpace(toolName)) return false;
            return currentSettings.TrustedTools.Any(t => string.Equals(t, toolName, StringComparison.OrdinalIgnoreCase));
        }

        public static bool HasGrant(string toolName, AppSettings? settings = null)
        {
            return IsToolGranted(toolName, settings);
        }

        public static bool IsToolGranted(string toolName, AppSettings? settings = null)
        {
            if (string.IsNullOrWhiteSpace(toolName)) return false;

            var currentSettings = settings ?? App.Settings ?? new AppSettings();
            if (currentSettings.PersistentGrantedTools?.Any(t => string.Equals(t, toolName, StringComparison.OrdinalIgnoreCase)) == true)
                return true;

            lock (GrantSync)
            {
                if (SessionGrantedTools.Contains(toolName)) return true;
                if (OneTimeGrantedTools.Contains(toolName)) return true;
            }

            return false;
        }

        public static ActionGrantScope GetGrantScope(string toolName, AppSettings? settings = null)
        {
            if (string.IsNullOrWhiteSpace(toolName)) return ActionGrantScope.None;

            var currentSettings = settings ?? App.Settings ?? new AppSettings();
            if (currentSettings.PersistentGrantedTools?.Any(t => string.Equals(t, toolName, StringComparison.OrdinalIgnoreCase)) == true)
                return ActionGrantScope.Persistent;

            lock (GrantSync)
            {
                if (SessionGrantedTools.Contains(toolName)) return ActionGrantScope.Session;
                if (OneTimeGrantedTools.Contains(toolName)) return ActionGrantScope.OneTime;
            }

            return ActionGrantScope.None;
        }

        public static bool GrantAction(string toolName, ActionGrantScope scope, AppSettings? settings = null)
        {
            if (string.IsNullOrWhiteSpace(toolName)) return false;
            if (scope == ActionGrantScope.None) return false;

            var currentSettings = settings ?? App.Settings ?? new AppSettings();
            currentSettings.PersistentGrantedTools ??= new List<string>();

            switch (scope)
            {
                case ActionGrantScope.Persistent:
                    if (!currentSettings.PersistentGrantedTools.Any(t => string.Equals(t, toolName, StringComparison.OrdinalIgnoreCase)))
                        currentSettings.PersistentGrantedTools.Add(toolName);
                    lock (GrantSync)
                    {
                        SessionGrantedTools.Remove(toolName);
                        OneTimeGrantedTools.Remove(toolName);
                    }
                    return true;
                case ActionGrantScope.Session:
                    lock (GrantSync)
                    {
                        SessionGrantedTools.Add(toolName);
                        OneTimeGrantedTools.Remove(toolName);
                    }
                    return true;
                case ActionGrantScope.OneTime:
                    lock (GrantSync)
                    {
                        OneTimeGrantedTools.Add(toolName);
                        SessionGrantedTools.Remove(toolName);
                    }
                    return true;
                default:
                    return false;
            }
        }

        public static bool RevokeAction(string toolName, AppSettings? settings = null)
        {
            if (string.IsNullOrWhiteSpace(toolName)) return false;

            var currentSettings = settings ?? App.Settings ?? new AppSettings();
            if (currentSettings.PersistentGrantedTools != null)
                currentSettings.PersistentGrantedTools.RemoveAll(t => string.Equals(t, toolName, StringComparison.OrdinalIgnoreCase));

            lock (GrantSync)
            {
                SessionGrantedTools.Remove(toolName);
                OneTimeGrantedTools.Remove(toolName);
            }

            return true;
        }

        public static bool ConsumeOneTimeGrant(string toolName)
        {
            if (string.IsNullOrWhiteSpace(toolName)) return false;

            lock (GrantSync)
            {
                if (!OneTimeGrantedTools.Contains(toolName)) return false;
                OneTimeGrantedTools.Remove(toolName);
                return true;
            }
        }

        public static void ClearSessionGrants()
        {
            lock (GrantSync)
            {
                SessionGrantedTools.Clear();
                OneTimeGrantedTools.Clear();
            }
        }

        public static bool RequiresConfirmation(string toolName, AppSettings? settings = null, ToolRiskLevel? explicitRiskLevel = null)
        {
            var risk = explicitRiskLevel ?? GetRiskLevel(toolName);
            if (risk == ToolRiskLevel.None) return false;

            var currentSettings = settings ?? App.Settings ?? new AppSettings();
            var scope = GetGrantScope(toolName, currentSettings);
            if (scope != ActionGrantScope.None)
                return false;

            var approvalMode = NormalizeApprovalMode(currentSettings.ActionApprovalMode);
            if (approvalMode == "AllowTrusted" && IsTrustedTool(toolName, currentSettings))
                return false;

            return approvalMode switch
            {
                "AlwaysAsk" => true,
                "AskForRisky" => risk >= ToolRiskLevel.Medium,
                "AllowTrusted" => risk >= ToolRiskLevel.Low,
                _ => risk >= ToolRiskLevel.Medium
            };
        }

        public static bool ConfirmAction(string toolName, string actionDescription, AppSettings? settings = null, ToolRiskLevel? explicitRiskLevel = null, string? companion = null, bool requireOneTimeApproval = false)
        {
            var currentSettings = settings ?? App.Settings ?? new AppSettings();
            var risk = explicitRiskLevel ?? GetRiskLevel(toolName);
            var existingScope = requireOneTimeApproval ? ActionGrantScope.None : GetGrantScope(toolName, currentSettings);
            if (existingScope == ActionGrantScope.OneTime)
            {
                ConsumeOneTimeGrant(toolName);
                ActionAuditLog.Record(
                    toolName,
                    companion,
                    actionDescription,
                    $"One-time grant consumed before action. Risk={risk}; grant={existingScope}.",
                    success: true,
                    approved: true,
                    grantScope: existingScope.ToString(),
                    riskLevel: risk.ToString(),
                    source: "approval");
                return true;
            }

            if (!requireOneTimeApproval && !RequiresConfirmation(toolName, currentSettings, risk))
            {
                ActionAuditLog.Record(
                    toolName,
                    companion,
                    actionDescription,
                    $"Auto-approved under policy. Risk={risk}; grant={existingScope}; approvalMode={NormalizeApprovalMode(currentSettings.ActionApprovalMode)}.",
                    success: true,
                    approved: true,
                    grantScope: existingScope.ToString(),
                    riskLevel: risk.ToString(),
                    source: "approval");
                return true;
            }

            var mode = NormalizeApprovalMode(currentSettings.ActionApprovalMode);
            var message =
                $"Aurora needs approval before this side-effecting action runs.{Environment.NewLine}{Environment.NewLine}" +
                $"Tool: {toolName}{Environment.NewLine}" +
                $"Current grant: {existingScope}{Environment.NewLine}" +
                $"Risk: {risk}{Environment.NewLine}" +
                $"Policy: {mode}{Environment.NewLine}{Environment.NewLine}" +
                $"Description: {ActionAuditLog.RedactSensitive(actionDescription)}{Environment.NewLine}{Environment.NewLine}" +
                "Choose how Aurora should handle this action:";

            if (Application.Current == null)
            {
                ActionAuditLog.Record(
                    toolName,
                    companion,
                    actionDescription,
                    $"Approval required but no UI dispatcher was available. Risk={risk}; policy={mode}; grant={existingScope}.",
                    success: false,
                    approved: false,
                    grantScope: existingScope.ToString(),
                    riskLevel: risk.ToString(),
                    error: "No user approval UI was available.",
                    source: "approval");
                return false;
            }

            var grantScope = Application.Current.Dispatcher.Invoke(() => ShowApprovalWindow(message, requireOneTimeApproval));
            switch (grantScope)
            {
                case ActionGrantScope.Persistent:
                    GrantAction(toolName, ActionGrantScope.Persistent, currentSettings);
                    currentSettings.Save();
                    ActionAuditLog.Record(
                        toolName,
                        companion,
                        actionDescription,
                        $"Approval granted with persistent scope. Risk={risk}; policy={mode}.",
                        success: true,
                        approved: true,
                        grantScope: grantScope.ToString(),
                        riskLevel: risk.ToString(),
                        source: "approval");
                    return true;
                case ActionGrantScope.Session:
                    GrantAction(toolName, ActionGrantScope.Session, currentSettings);
                    ActionAuditLog.Record(
                        toolName,
                        companion,
                        actionDescription,
                        $"Approval granted with session scope. Risk={risk}; policy={mode}.",
                        success: true,
                        approved: true,
                        grantScope: grantScope.ToString(),
                        riskLevel: risk.ToString(),
                        source: "approval");
                    return true;
                case ActionGrantScope.OneTime:
                    ActionAuditLog.Record(
                        toolName,
                        companion,
                        actionDescription,
                        $"Approval granted with one-time scope. Risk={risk}; policy={mode}.",
                        success: true,
                        approved: true,
                        grantScope: grantScope.ToString(),
                        riskLevel: risk.ToString(),
                        source: "approval");
                    return true;
                default:
                    if (!requireOneTimeApproval)
                        RevokeAction(toolName, currentSettings);
                    ActionAuditLog.Record(
                        toolName,
                        companion,
                        actionDescription,
                        $"Approval rejected or denied. Risk={risk}; policy={mode}; grant={existingScope}.",
                        success: false,
                        approved: false,
                        grantScope: existingScope.ToString(),
                        riskLevel: risk.ToString(),
                        error: "User denied the requested action.",
                        source: "approval");
                    return false;
            }
        }

        private static ActionGrantScope ShowApprovalWindow(string message, bool requireOneTimeApproval)
        {
            var buttons = new System.Windows.Controls.WrapPanel
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                Margin = new System.Windows.Thickness(0)
            };
            var allowOnce = CreateGrantButton("Allow once", ActionGrantScope.OneTime);
            allowOnce.IsDefault = !requireOneTimeApproval;
            buttons.Children.Add(allowOnce);
            if (!requireOneTimeApproval)
            {
                buttons.Children.Add(CreateGrantButton("Allow for this session", ActionGrantScope.Session));
                buttons.Children.Add(CreateGrantButton("Always allow", ActionGrantScope.Persistent));
            }
            buttons.Children.Add(CreateGrantButton("Deny", ActionGrantScope.None));

            var layout = new System.Windows.Controls.Grid { Margin = new System.Windows.Thickness(16) };
            layout.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            var messageScroll = new System.Windows.Controls.ScrollViewer
            {
                VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
                Margin = new System.Windows.Thickness(0, 0, 0, 12),
                Content = new System.Windows.Controls.TextBlock
                {
                    Text = message,
                    TextWrapping = System.Windows.TextWrapping.Wrap,
                    FontSize = 14,
                    Foreground = System.Windows.Media.Brushes.White
                }
            };
            System.Windows.Controls.Grid.SetRow(buttons, 1);
            layout.Children.Add(messageScroll);
            layout.Children.Add(buttons);

            var workArea = SystemParameters.WorkArea;
            var window = new Window
            {
                Width = Math.Min(560, workArea.Width),
                Height = Math.Min(460, workArea.Height * 0.9),
                MinWidth = 420,
                MinHeight = 300,
                MaxHeight = workArea.Height,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.CanResize,
                Title = "Aurora approval required",
                ShowInTaskbar = true,
                Topmost = true,
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x14, 0x14, 0x22)),
                Foreground = System.Windows.Media.Brushes.White,
                Content = layout
            };
            ActionGrantScope result = ActionGrantScope.None;
            foreach (System.Windows.Controls.Button button in buttons.Children)
            {
                button.Click += (_, _) =>
                {
                    result = (ActionGrantScope)button.Tag;
                    window.DialogResult = true;
                };
            }

            window.ShowDialog();
            return result;
        }

        private static System.Windows.Controls.Button CreateGrantButton(string text, ActionGrantScope scope)
        {
            return new System.Windows.Controls.Button
            {
                Content = text,
                Tag = scope,
                Margin = new System.Windows.Thickness(8),
                MinWidth = 150,
                MinHeight = 36,
                Padding = new System.Windows.Thickness(14, 6, 14, 6),
                IsCancel = scope == ActionGrantScope.None,
                Background = scope == ActionGrantScope.None
                    ? System.Windows.Media.Brushes.Firebrick
                    : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x4F, 0x46, 0xC8)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderBrush = System.Windows.Media.Brushes.White,
                BorderThickness = new System.Windows.Thickness(1),
                FontWeight = FontWeights.SemiBold
            };
        }
    }
}
