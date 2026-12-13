// Decides whether CI pushes a server image and updates the Edgegap app.
// The API token is never copied into the plan, the notice, or a log line.
using System;
using System.Collections.Generic;

namespace StreetEmpire.Multiplayer
{
    public enum DeployStep
    {
        Skip,
        Push,
    }

    public sealed class DeployPlan
    {
        public DeployStep Step;
        public string Notice = "";
        public string Version = "";
        public string Image = "";
        public string[] MissingSecrets = Array.Empty<string>();
    }

    public static class EdgegapDeploy
    {
        public const string AppName = "street-empire";
        public const string TokenSecret = "EDGEGAP_API_TOKEN";
        public const string RegistryUserSecret = "EDGEGAP_REGISTRY_USERNAME";
        public const string RegistryTokenSecret = "EDGEGAP_REGISTRY_TOKEN";
        public const string RegistryProjectSecret = "EDGEGAP_REGISTRY_PROJECT";
        public const string ApiBase = "https://api.edgegap.com";
        public const string RegistryHost = "registry.edgegap.com";
        public const int GamePort = 7777;
        public const string PortName = "gameport";
        public const string SkipNotice = "EDGEGAP_API_TOKEN is not set. Skipping the image push and the Edgegap application update.";

        public static DeployPlan Plan(string apiToken, string registryUser, string registryToken, string registryProject, string version)
        {
            if (string.IsNullOrWhiteSpace(apiToken))
            {
                return new DeployPlan { Step = DeployStep.Skip, Notice = SkipNotice };
            }

            var missing = new List<string>();
            if (string.IsNullOrWhiteSpace(registryUser)) missing.Add(RegistryUserSecret);
            if (string.IsNullOrWhiteSpace(registryToken)) missing.Add(RegistryTokenSecret);
            if (string.IsNullOrWhiteSpace(registryProject)) missing.Add(RegistryProjectSecret);
            if (missing.Count > 0)
            {
                return new DeployPlan
                {
                    Step = DeployStep.Skip,
                    MissingSecrets = missing.ToArray(),
                    Notice = "EDGEGAP_API_TOKEN is set, but registry secrets are missing: "
                        + string.Join(", ", missing)
                        + ". Skipping the image push. Copy them from the Edgegap Container Registry page.",
                };
            }

            string ver = SanitizeVersion(version);
            string project = registryProject.Trim().Trim('/');
            return new DeployPlan
            {
                Step = DeployStep.Push,
                Version = ver,
                Image = RegistryHost + "/" + project + "/" + AppName + ":" + ver,
                Notice = "Push " + AppName + " version " + ver,
            };
        }

        /// <summary>Release tags drop a single leading v. The tag "latest" is renamed because Edgegap caches it.</summary>
        public static string SanitizeVersion(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "untagged";
            raw = raw.Trim();
            const string prefix = "refs/tags/";
            if (raw.StartsWith(prefix, StringComparison.Ordinal)) raw = raw.Substring(prefix.Length);
            if (raw.Length > 1 && (raw[0] == 'v' || raw[0] == 'V') && raw[1] >= '0' && raw[1] <= '9')
                raw = raw.Substring(1);
            int n = raw.Length > 64 ? 64 : raw.Length;
            var chars = new char[n];
            for (int i = 0; i < n; i++)
            {
                char c = raw[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-';
                chars[i] = ok ? c : '-';
            }
            string version = new string(chars);
            if (version.Equals("latest", StringComparison.OrdinalIgnoreCase)) return "not-latest";
            return version.Length == 0 ? "untagged" : version;
        }
    }
}
