using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SIPSorcery.SIP;
using SIPSorcery.SIP.App;

namespace TaskFlowPBX
{
    public sealed class TrunkSettings
    {
        public bool Enabled { get; set; }
        public string RegistrarHost { get; set; } = "";
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
        public int ExpirySeconds { get; set; } = 300;
        public string[] TrunkNumberPatterns { get; set; } = Array.Empty<string>();
    }

    public sealed class SipTrunkService
    {
        private readonly SIPTransport _transport;
        private readonly TrunkSettings _cfg;
        private SIPRegistrationUserAgent? _regAgent;

        public event Action<string>? Log;

        public SipTrunkService(SIPTransport transport, string configPath)
        {
            _transport = transport;
            _cfg = System.Text.Json.JsonSerializer.Deserialize<TrunkSettings>(
                File.ReadAllText(configPath),
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new TrunkSettings();
        }

        public bool IsEnabled => _cfg.Enabled;

        public void Start()
        {
            if (!_cfg.Enabled)
            {
                Log?.Invoke("TRUNK: отключён в trunk.json");
                return;
            }

            var aor = new SIPURI(_cfg.Username, _cfg.RegistrarHost, null, SIPSchemesEnum.sip);

            // Contact на 0.0.0.0 — библиотека подставит фактический адрес канала,
            // как у клиента, только теперь регистрируемся мы — АТС.
            var contact = new SIPURI(_cfg.Username, "0.0.0.0", null, SIPSchemesEnum.sip);


            _regAgent = new SIPRegistrationUserAgent(
                _transport,
                null,
                aor,
                _cfg.Username,
                _cfg.Password,
                null,               // realm — определится из ответа провайдера
                _cfg.RegistrarHost,
                contact,
                _cfg.ExpirySeconds,
                null);

            _regAgent.Start();
            Log?.Invoke($"TRUNK: запускаю регистрацию на {_cfg.RegistrarHost} как {_cfg.Username}");
        }

        public void Stop() => _regAgent?.Stop();

        /// <summary>Нормализует номер к формату 7XXXXXXXXXX. Также съедает +, 8, пробелы и дефисы.</summary>
        public bool TryNormalizeNumber(string dialed, out string e164)
        {
            e164 = "";
            if (string.IsNullOrWhiteSpace(dialed)) return false;

            string d = Regex.Replace(dialed, @"\D", "");
            if (d.Length == 11 && d.StartsWith("8")) d = "7" + d[1..];

            if (d.Length == 11 && d.StartsWith("7")) { e164 = d; return true; }
            return false;
        }

        /// <summary>Совпадает ли номер с паттернами транка из trunk.json.</summary>
        public bool IsTrunkDestination(string dialed)
        {
            if (!TryNormalizeNumber(dialed, out _)) return false;
            return _cfg.TrunkNumberPatterns.Any(p => Regex.IsMatch(dialed, p));
        }
    }
}
