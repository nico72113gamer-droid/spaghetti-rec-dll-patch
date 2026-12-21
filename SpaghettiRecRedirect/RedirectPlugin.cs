using System;
using System.Linq;
using System.Net;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace SpaghettiRecRedirect
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class RedirectPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "nico72gamer.spaghettirec.redirect";
        public const string PluginName = "Spaghetti Rec Server Redirect";
        public const string PluginVersion = "1.0.0";

        private Harmony _harmony;
        private ConfigEntry<string> _targetOrigin;
        private ConfigEntry<string> _sourceHosts;
        private ConfigEntry<bool> _logRedirects;

        private void Awake()
        {
            _targetOrigin = Config.Bind("Redirect", "TargetOrigin",
                "https://spaghrec2023.nico72113gamer.workers.dev",
                "Replacement server origin. The original URL path and query string are preserved.");
            _sourceHosts = Config.Bind("Redirect", "SourceHosts",
                "rec.net;recroom.com;155.2.192.112",
                "Semicolon-separated source host suffixes to redirect, including the legacy RecNet name-server IP.");
            _logRedirects = Config.Bind("Logging", "LogRedirects", true,
                "Write redirected URLs to the BepInEx log.");

            Uri target;
            if (!Uri.TryCreate(_targetOrigin.Value.TrimEnd('/'), UriKind.Absolute, out target) ||
                (target.Scheme != Uri.UriSchemeHttp && target.Scheme != Uri.UriSchemeHttps))
            {
                Logger.LogError("TargetOrigin must be an absolute HTTP or HTTPS URL. Plugin will not patch requests.");
                return;
            }

            // The 2023 client can contact the legacy RecNet discovery service by IP.
            // Append it even when an older generated BepInEx config already exists.
            var configuredHosts = (_sourceHosts.Value ?? "").Split(';')
                .Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            if (!configuredHosts.Any(x => string.Equals(x.TrimStart('.'), "155.2.192.112", StringComparison.OrdinalIgnoreCase)))
            {
                configuredHosts.Add("155.2.192.112");
                _sourceHosts.Value = string.Join(";", configuredHosts);
            }

            RedirectRules.Configure(target, _sourceHosts.Value, _logRedirects.Value, Logger);
            _harmony = new Harmony(PluginGuid);
            PatchUnityWebRequest();
            PatchSystemNetWebRequest();
            Logger.LogInfo("Redirect plugin loaded. Target: " + target.GetLeftPart(UriPartial.Authority));
        }

        private void PatchUnityWebRequest()
        {
            // Resolve Unity's type at runtime so the project does not need game-specific Unity DLLs.
            var type = AccessTools.TypeByName("UnityEngine.Networking.UnityWebRequest");
            var setter = type == null ? null : AccessTools.PropertySetter(type, "url");
            if (setter == null)
            {
                Logger.LogWarning("UnityWebRequest.url setter was not found; that request path will not be intercepted.");
                return;
            }

            _harmony.Patch(setter, prefix: new HarmonyMethod(typeof(RedirectPlugin), nameof(RewriteUnityUrl)));
            Logger.LogInfo("Patched UnityWebRequest.url.");
        }

        private void PatchSystemNetWebRequest()
        {
            var create = AccessTools.Method(typeof(WebRequest), "Create", new[] { typeof(string) });
            if (create == null)
            {
                Logger.LogWarning("WebRequest.Create(string) was not found.");
                return;
            }

            _harmony.Patch(create, prefix: new HarmonyMethod(typeof(RedirectPlugin), nameof(RewriteWebRequestUrl)));
            Logger.LogInfo("Patched WebRequest.Create(string).");
        }

        private static void RewriteUnityUrl(ref string value)
        {
            value = RedirectRules.Rewrite(value);
        }

        private static void RewriteWebRequestUrl(ref string requestUriString)
        {
            requestUriString = RedirectRules.Rewrite(requestUriString);
        }

        private void OnDestroy()
        {
            if (_harmony != null) _harmony.UnpatchSelf();
        }
    }

    internal static class RedirectRules
    {
        private static Uri _target;
        private static string[] _hosts = Array.Empty<string>();
        private static bool _log;
        private static BepInEx.Logging.ManualLogSource _logger;

        internal static void Configure(Uri target, string hosts, bool log, BepInEx.Logging.ManualLogSource logger)
        {
            _target = target;
            _hosts = (hosts ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim().TrimStart('.').ToLowerInvariant())
                .Where(x => x.Length > 0).ToArray();
            _log = log;
            _logger = logger;
        }

        internal static string Rewrite(string original)
        {
            if (string.IsNullOrWhiteSpace(original) || _target == null) return original;

            Uri source;
            if (!Uri.TryCreate(original, UriKind.Absolute, out source)) return original;
            if (source.Scheme != Uri.UriSchemeHttp && source.Scheme != Uri.UriSchemeHttps) return original;
            if (string.Equals(source.Host, _target.Host, StringComparison.OrdinalIgnoreCase)) return original;

            bool matches = _hosts.Any(host =>
                source.Host.Equals(host, StringComparison.OrdinalIgnoreCase) ||
                source.Host.EndsWith("." + host, StringComparison.OrdinalIgnoreCase));
            if (!matches) return original;

            var builder = new UriBuilder(source)
            {
                Scheme = _target.Scheme,
                Host = _target.Host,
                Port = _target.IsDefaultPort ? -1 : _target.Port
            };
            string rewritten = builder.Uri.AbsoluteUri;
            if (_log) _logger.LogInfo("Redirected " + source.Host + source.PathAndQuery + " -> " + builder.Uri.Host + builder.Uri.PathAndQuery);
            return rewritten;
        }
    }
}
