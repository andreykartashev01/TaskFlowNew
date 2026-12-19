using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using SIPSorcery.SIP;
using SIPSorcery.SIP.App;
using SIPSorcery.Media;
using SIPSorceryMedia.Abstractions;
using SIPSorceryMedia.Windows;

namespace TaskFlowClient
{
    public enum CallState { Idle, Ringing, InCall }

    public class SipCallService
    {
        public static SipCallService Instance { get; } = new SipCallService();

        private readonly SIPTransport _transport;
        private SIPUserAgent? _ua;
        private SIPRegistrationUserAgent? _reg;
        private VoIPMediaSession? _session;
        private SIPServerUserAgent? _pendingUas;

        public bool IsRegistered { get; private set; }
        public CallState State { get; private set; } = CallState.Idle;
        public string? IncomingNumber { get; private set; }

        // События приходят из сетевых потоков — в UI оборачивать в Dispatcher.Invoke!
        public event Action<string>? StatusChanged;
        public event Action? CallStarted;
        public event Action? CallEnded;
        public event Action? IncomingCall;

        // Файловый лог вместо MessageBox: события из фоновых потоков,
        // а окно сообщения оттуда показывается ненадёжно.
        public static void SipLog(string message)
        {
            try
            {
                var dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "TaskFlowClient");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "sip-log.txt"),
                    $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
            catch { }
        }

        public SipCallService()
        {
            try
            {
                SIPSorcery.LogFactory.Set(new FileLoggerFactory("sip-lib-log.txt"));
            }
            catch (Exception ex)
            {
                SipLog("Не удалось подключить внутренний журнал: " + ex.Message);
            }


            _transport = new SIPTransport();

            try
            {
                // По документации SIPSorcery транспорт обязан иметь хотя бы один канал.
                // Порт 0 = случайный (эфемерный), чтобы не конфликтовать с АТС на 5060.
                _transport.AddSIPChannel(new SIPUDPChannel(new IPEndPoint(IPAddress.Any, 5065)));
                SipLog("SIP-канал добавлен: udp/0.0.0.0:5065");               
            }
            catch (Exception ex)
            {
                SipLog("Не удалось добавить канал: " + ex);
            }

            // Трассировка всего SIP-трафика транспорта — вместо внутреннего лога библиотеки,
            // который в WPF-приложении без консоли пропадает.
            _transport.SIPRequestInTraceEvent += (local, remote, req) =>
                SipLog($"REQ IN  {remote} -> {local}: {req.Method} {req.URI}");
            _transport.SIPResponseInTraceEvent += (local, remote, resp) =>
            {
                SipLog($"RSP IN  {remote} -> {local}: {resp.Status}");
                if (resp.Body != null) SipLog("SDP: " + resp.Body);
            };
            _transport.SIPRequestOutTraceEvent += (local, remote, req) =>
                SipLog($"REQ OUT {local} -> {remote}: {req.Method} {req.URI}");
            _transport.SIPResponseOutTraceEvent += (local, remote, resp) =>
                SipLog($"RSP OUT {local} -> {remote}: {resp.Status}");
        }

        private VoIPMediaSession? CreateSession()
        {
            try
            {
                // Воспроизведение — на динамик (источник записи отключён),
                // вместо микрофона — программный источник тишины.
                var sink = new WindowsAudioEndPoint(new AudioEncoder(), disableSource: true);
                var source = new AudioExtrasSource(new AudioEncoder(),
                    new AudioSourceOptions { AudioSource = AudioSourcesEnum.None });

                var session = new VoIPMediaSession(new MediaEndPoints
                {
                    AudioSource = source,
                    AudioSink = sink
                });
         
                session.AcceptRtpFromAny = true;
                return session;
            }
            catch (Exception ex)
            {
                SipLog("Не удалось создать медиа-сессию: " + ex.Message);
                StatusChanged?.Invoke("Проблема с медиа-сессией");
                return null;
            }
        }


        /// <summary>Регистрация на сервере. Вызывать один раз при старте приложения.</summary>
        public void Connect()
        {
            var s = SipSettings.Current;
            SipLog($"Connect: Login='{s.Login}', Server='{s.Server}', DisplayName='{s.DisplayName}'");

            try
            {
                _ua = new SIPUserAgent(_transport, null, true);

                _ua.ClientCallRinging += (uac, resp) => StatusChanged?.Invoke("Гудки…");
                _ua.ClientCallAnswered += (uac, resp) =>
                {
                    State = CallState.InCall;
                    CallStarted?.Invoke();
                };
                _ua.ClientCallFailed += (uac, err, resp) =>
                {
                    State = CallState.Idle;
                    SipLog("Исходящий не дозвонился: " + err);
                    StatusChanged?.Invoke($"Не дозвонился: {err}");
                    CallEnded?.Invoke();
                };
                _ua.OnCallHungup += (dialogue) =>
                {
                    State = CallState.Idle;
                    CallEnded?.Invoke();
                };
                _ua.OnIncomingCall += HandleIncoming;

                if (!SIPURI.TryParse($"sip:{s.Login}@{s.Server}", out var aor))
                {
                    SipLog("AOR не распарсился, беру 127.0.0.1");
                    SIPURI.TryParse($"sip:{s.Login}@127.0.0.1", out aor);
                }
                SipLog($"AOR: {aor}");

                string displayName = string.IsNullOrWhiteSpace(s.DisplayName) ? s.Login : s.DisplayName;

                var contactURI = SIPURI.ParseSIPURI($"sip:{s.Login}@127.0.0.1:5065");

                _reg = new SIPRegistrationUserAgent(
                    _transport,
                    null,
                    aor,
                    s.Login,
                    s.Password,
                    null,
                    s.Server,
                    contactURI,                       // <-- вместо null
                    120,
                    new[] { $"X-DisplayName: {displayName}" });

                _reg.RegistrationSuccessful += (uri, resp) =>
                {
                    IsRegistered = true;
                    SipLog("РЕГИСТРАЦИЯ УСПЕШНА: " + uri);
                    StatusChanged?.Invoke("SIP: на связи");
                };
                _reg.RegistrationFailed += (uri, resp, msg) =>
                {
                    IsRegistered = false;
                    SipLog($"РЕГИСТРАЦИЯ НЕ УДАЛАСЬ: uri={uri}, resp={resp?.StatusCode}, msg={msg ?? "нет ответа"}");
                    StatusChanged?.Invoke($"Регистрация не прошла: {msg ?? "нет ответа"}");
                };

                SipLog("Запускаю агент регистрации…");
                _reg.Start();
                SipLog("Start() вернулся без исключений");
            }
            catch (Exception ex)
            {
                SipLog("ИСКЛЮЧЕНИЕ в Connect: " + ex);
            }
        }

        /// <summary>Исходящий звонок. Открыть CallWindow ДО вызова этого метода.</summary>
        public async Task<bool> CallAsync(string number)
        {
            if (State != CallState.Idle)
            {
                StatusChanged?.Invoke("Уже идёт звонок");
                return false;
            }

            var normalized = PhoneNormalizer.Normalize(number);
            if (normalized == null)
            {
                SipLog($"Не удалось разобрать номер: '{number}'");
                StatusChanged?.Invoke("Не удалось разобрать номер");
                return false;
            }

            var s = SipSettings.Current;
            // И внутренние (101), и внешние (+7916…) идут на один и тот же PBX:
            // маршрутизацию решает сервер.
            
            // в CallAsync после CreateSession():
            _session = CreateSession();
            if (_session == null)
            {
                State = CallState.Idle;
                CallEnded?.Invoke();
                return false;
            }

            State = CallState.Ringing;
            StatusChanged?.Invoke("Вызов…");
            SipLog($"Исходящий вызов: {normalized} @ {s.Server}");

            bool answered = await _ua!.Call(
                $"sip:{normalized}@{s.Server}", s.Login, s.Password, _session, 60);

            if (!answered && State == CallState.Ringing)
            {
                State = CallState.Idle;
                CallEnded?.Invoke();
            }
            return answered;
        }

        public void Hangup()
        {
            try
            {
                if (_ua!.IsCalling) _ua.Cancel();
                else _ua.Hangup();
            }
            catch { }
            State = CallState.Idle;
            CallEnded?.Invoke();
        }

        // ---------- ВХОДЯЩИЕ ----------

        private void HandleIncoming(SIPUserAgent ua, SIPRequest req)
        {
            if (State != CallState.Idle)
            {
                ua.AcceptCall(req).Reject(SIPResponseStatusCodesEnum.BusyHere, null, null);
                return;
            }

            _pendingUas = ua.AcceptCall(req);
            IncomingNumber = req.Header?.From?.FromName ?? req.Header?.From?.FromURI?.User ?? "неизвестный";
            SipLog($"Входящий звонок от: {IncomingNumber}");
            _pendingUas.Progress(SIPResponseStatusCodesEnum.Ringing, null, null, null, null);
            State = CallState.Ringing;
            IncomingCall?.Invoke();
        }

        public void AnswerIncoming()
        {
            if (_pendingUas == null || _ua == null) return;
            // в AnswerIncoming:
            _session = CreateSession();
            if (_session == null)
            {
                DeclineIncoming();
                return;
            }
            _ = AnswerInternal();
        }

        private async Task AnswerInternal()
        {
            bool ok = await _ua!.Answer(_pendingUas!, _session!);
            _pendingUas = null;
            if (ok)
            {
                State = CallState.InCall;
                CallStarted?.Invoke();
            }
            else
            {
                State = CallState.Idle;
                CallEnded?.Invoke();
            }
        }

        public void DeclineIncoming()
        {
            try { _pendingUas?.Reject(SIPResponseStatusCodesEnum.BusyHere, null, null); } catch { }
            _pendingUas = null;
            State = CallState.Idle;
            CallEnded?.Invoke();
        }
    }

    // Мост для внутреннего журнала SIPSorcery: пишет в файл.
    // Для классов регистрации — подробно, для остального — только ошибки.
    // Собственная фабрика: не требует пакета Microsoft.Extensions.Logging,
    // реализует интерфейс из Microsoft.Extensions.Logging.Abstractions.
    public class FileLoggerFactory : Microsoft.Extensions.Logging.ILoggerFactory
    {
        private readonly string _path;

        public FileLoggerFactory(string fileName)
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "TaskFlowClient");
            Directory.CreateDirectory(dir);
            _path = Path.Combine(dir, fileName);
        }

        public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName)
            => new SipsorceryFileLogger(_path, categoryName);

        public void AddProvider(Microsoft.Extensions.Logging.ILoggerProvider provider) { }
        public void Dispose() { }
    }

    // Сам логгер: для классов регистрации и SIP-агента — подробно,
    // для остального — только ошибки и предупреждения.
    public class SipsorceryFileLogger : Microsoft.Extensions.Logging.ILogger
    {
        private readonly string _path;
        private readonly string _category;

        public SipsorceryFileLogger(string path, string category)
        {
            _path = path;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel,
            Microsoft.Extensions.Logging.EventId eventId,
            TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            try
            {
                bool important = _category.Contains("Registration") ||
                                 _category.Contains("SIPUserAgent") ||
                                 logLevel >= Microsoft.Extensions.Logging.LogLevel.Warning;
                if (!important) return;

                File.AppendAllText(_path,
                    $"{DateTime.Now:HH:mm:ss.fff} [{logLevel}] [{_category}] {formatter(state, exception)}" +
                    (exception != null ? " || " + exception : string.Empty) +
                    Environment.NewLine);
            }
            catch { }
        }
    }
}
