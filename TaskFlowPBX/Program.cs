using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Serilog;
using Serilog.Extensions.Logging;
using SIPSorcery.Media;
using SIPSorcery.Net;
using SIPSorcery.SIP;
using SIPSorcery.SIP.App;
using SIPSorceryMedia.Abstractions;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace TaskFlowPBX;

public class Registration
{
    public string Extension;
    public string Contact;
    public string Remote;
    public string DisplayName;
    public DateTime RegisteredAt;
    public int Expiry;
    public bool IsExpired => RegisteredAt.AddSeconds(Expiry) <= DateTime.UtcNow;
}

public class PbxConfig
{
    public Dictionary<string, string> Accounts = new()
    {
        ["101"] = "101",
        ["102"] = "102",
        ["103"] = "103",
    };

    public TrunkConfig Trunk = new();

    public class TrunkConfig
    {
        public string Host = "";
        public int Port = 5060;
        public string Username = "";
        public string Password = "";
        // Куда направлять входящие с транка (звонки с реальных номеров)
        public string IncomingExtension = "101";
    }
}

public static class Program
{
    private const string CONFIG_PATH = @"C:\new\TaskFlow\pbxconfig.json";
    private const string REGS_PATH = @"C:\new\TaskFlow\registrations.json";

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private static ILogger Log = NullLogger.Instance;
    private static readonly SIPTransport _sipTransport = new SIPTransport();
    private static PbxConfig _cfg = new();
    private static readonly ConcurrentDictionary<string, Registration> _registrations = new();
    private static SIPRegistrationUserAgent? _trunkRegAgent;

    // Дедупликация UDP-ретрансмиссий INVITE: CallId -> время первой копии
    private static readonly ConcurrentDictionary<string, DateTime> _recentInvites = new();

    // Активные диалоги (CallId), за которые отвечают SIPUserAgent'ы текущих звонков
    private static readonly ConcurrentDictionary<string, byte> _activeCallIds = new();

    private static async Task<int> Main()
    {
        Log = AddLogger();
        LoadConfig();
        LoadRegistrations();

        Console.WriteLine("TaskFlow PBX");
        Console.WriteLine($"Extensions: {string.Join(", ", _cfg.Accounts.Keys)}");
        Console.WriteLine(_cfg.Trunk.Host == ""
            ? "Trunk: not configured"
            : $"Trunk: {_cfg.Trunk.Username}@{_cfg.Trunk.Host}:{_cfg.Trunk.Port}");
        Console.WriteLine("SIP: udp/0.0.0.0:5060");
        Console.WriteLine("Press ctrl-c to exit.");

        _sipTransport.AddSIPChannel(new SIPUDPChannel(new IPEndPoint(IPAddress.Any, 5060)));

        _sipTransport.SIPTransportRequestReceived += OnSipRequest;
        _sipTransport.SIPRequestInTraceEvent += (lep, rep, req) => Log.LogDebug("REQ IN  {Remote}->{Local}: {Line}", rep, lep, req.StatusLine);
        _sipTransport.SIPRequestOutTraceEvent += (lep, rep, req) => Log.LogDebug("REQ OUT {Local}->{Remote}: {Line}", lep, rep, req.StatusLine);
        _sipTransport.SIPResponseInTraceEvent += (lep, rep, resp) => Log.LogDebug("RSP IN  {Remote}->{Local}: {Desc}", rep, lep, resp.ShortDescription);
        _sipTransport.SIPResponseOutTraceEvent += (lep, rep, resp) => Log.LogDebug("RSP OUT {Local}->{Remote}: {Desc}", lep, rep, resp.ShortDescription);

        new Timer(_ => CleanupRegistrations(), null, 10000, 10000);

        StartTrunkRegistration();

        await Task.Delay(-1);
        return 0;
    }

    // ---------- Транк: регистрация на провайдере ----------

    private static void StartTrunkRegistration()
    {
        if (string.IsNullOrWhiteSpace(_cfg.Trunk.Host) || string.IsNullOrWhiteSpace(_cfg.Trunk.Username))
        {
            Log.LogInformation("Trunk registration skipped: not configured.");
            return;
        }

        try
        {
            string server = _cfg.Trunk.Port == 5060
                ? _cfg.Trunk.Host
                : $"{_cfg.Trunk.Host}:{_cfg.Trunk.Port}";

            _trunkRegAgent = new SIPRegistrationUserAgent(
                _sipTransport,
                _cfg.Trunk.Username,
                _cfg.Trunk.Password,
                server,
                300);

/*            _trunkRegAgent.RegistrationSuccessful += async (msg) =>
                Log.LogInformation("TRUNK: регистрация успешна на {Host}.", _cfg.Trunk.Host);
            _trunkRegAgent.RegistrationTemporaryFailure += async (msg) =>
                Log.LogWarning("TRUNK: временный сбой регистрации: {Message}", msg);
            _trunkRegAgent.RegistrationFailed += async (msg) =>
                Log.LogError("TRUNK: регистрация отклонена: {Message}", msg);
*/
            _trunkRegAgent.Start();
            Log.LogInformation("TRUNK: запускаю регистрацию на {Server} как {User}.",
                server, _cfg.Trunk.Username);
        }
        catch (Exception excp)
        {
            Log.LogWarning("TRUNK registration start failed: {Message}\n{Stack}", excp.Message, excp.StackTrace);
        }
    }


    // ---------- Конфиг и персистентность ----------

    private static void LoadConfig()
    {
        try
        {
            if (File.Exists(CONFIG_PATH))
                _cfg = JsonSerializer.Deserialize<PbxConfig>(File.ReadAllText(CONFIG_PATH)) ?? new PbxConfig();
            else
                File.WriteAllText(CONFIG_PATH, JsonSerializer.Serialize(_cfg, JsonOpts));
        }
        catch (Exception excp)
        {
            Log.LogWarning("Config load failed, using defaults: {Message}", excp.Message);
            _cfg = new PbxConfig();
        }
    }

    private static void LoadRegistrations()
    {
        try
        {
            if (!File.Exists(REGS_PATH)) return;
            var list = JsonSerializer.Deserialize<List<Registration>>(File.ReadAllText(REGS_PATH)) ?? new List<Registration>();
            foreach (var r in list)
            {
                if (!r.IsExpired)
                    _registrations[r.Extension] = r;
            }
            Log.LogInformation("Restored registrations: {List}.", string.Join(", ", _registrations.Keys));
        }
        catch (Exception excp)
        {
            Log.LogWarning("Registrations restore failed: {Message}", excp.Message);
        }
    }

    private static void SaveRegistrations()
    {
        try
        {
            File.WriteAllText(REGS_PATH, JsonSerializer.Serialize(_registrations.Values.ToList(), JsonOpts));
        }
        catch (Exception excp)
        {
            Log.LogWarning("Registrations save failed: {Message}", excp.Message);
        }
    }

    private static async Task OnSipRequest(SIPEndPoint local, SIPEndPoint remote, SIPRequest request)
    {
        try
        {
            switch (request.Method)
            {
                case SIPMethodsEnum.REGISTER:
                    await HandleRegister(request, remote);
                    break;

                case SIPMethodsEnum.INVITE:
                    await HandleInvite(local, remote, request);
                    break;

                case SIPMethodsEnum.OPTIONS:
                    await _sipTransport.SendResponseAsync(
                        SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.Ok, null));
                    break;

                case SIPMethodsEnum.BYE:
                    string byeCallId = request.Header.CallId;
                    if (string.IsNullOrEmpty(byeCallId) || !_activeCallIds.ContainsKey(byeCallId))
                    {
                        Log.LogInformation("Stray BYE from {Remote} (call {CallId}) answered with 481.", remote, byeCallId);
                        await _sipTransport.SendResponseAsync(SIPResponse.GetResponse(
                            request, SIPResponseStatusCodesEnum.CallLegTransactionDoesNotExist, null));
                    }
                    break;

                default:
                    Log.LogDebug("Request {Method} from {Remote} ignored.", request.Method, remote);
                    break;
            }
        }
        catch (Exception excp)
        {
            Log.LogWarning("Exception handling {Method}: {Message}\n{Stack}", request.Method, excp.Message, excp.StackTrace);
        }
    }

    // ---------- Регистрация ----------

    private static async Task HandleRegister(SIPRequest request, SIPEndPoint remote)
    {
        string user = request.Header.From?.FromURI?.User;

        if (string.IsNullOrEmpty(user) || !_cfg.Accounts.ContainsKey(user))
        {
            Log.LogWarning("REGISTER from unknown extension {User} rejected ({Remote}).", user, remote);
            await _sipTransport.SendResponseAsync(
                SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.Forbidden, "Unknown extension"));
            return;
        }

        int expiry = (int)request.Header.Expires;
        if (request.Header.Contact != null && request.Header.Contact.Count > 0 &&
            request.Header.Contact[0].Expires > 0)
        {
            expiry = (int)request.Header.Contact[0].Expires;
        }

        string displayName = request.Header.GetUnknownHeaderValue("X-DisplayName");

        if (request.Header.Contact == null || request.Header.Contact.Count == 0 || expiry <= 0)
        {
            if (_registrations.TryRemove(user, out _))
            {
                SaveRegistrations();
                Log.LogInformation("De-registered {User}.", user);
            }
            await SendRegisterResponse(request, 0);
            return;
        }

        _registrations[user] = new Registration
        {
            Extension = user,
            Contact = request.Header.Contact[0].ContactURI.ToString(),
            Remote = remote.ToString(),
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? user : displayName,
            RegisteredAt = DateTime.UtcNow,
            Expiry = expiry,
        };
        SaveRegistrations();

        Log.LogInformation("Registered {User} ({Name}) -> {Contact} (from {Remote}, {Expiry}s).",
            user, _registrations[user].DisplayName, _registrations[user].Contact, remote, expiry);
        await SendRegisterResponse(request, expiry);
    }

    private static Task SendRegisterResponse(SIPRequest request, int expiry)
    {
        var ok = SIPResponse.GetResponse(request, SIPResponseStatusCodesEnum.Ok, null);
        ok.Header.Expires = expiry;
        ok.Header.Contact = request.Header.Contact;
        var txn = new SIPNonInviteTransaction(_sipTransport, request, null);
        txn.SendResponse(ok);
        return Task.CompletedTask;
    }

    // ---------- Звонки ----------

    private static async Task HandleInvite(SIPEndPoint local, SIPEndPoint remote, SIPRequest invite)
    {
        if (!string.IsNullOrEmpty(invite.Header.To?.ToTag)) return;

        string inviteCallId = invite.Header.CallId;
        if (!string.IsNullOrEmpty(inviteCallId) &&
            _recentInvites.TryGetValue(inviteCallId, out var seen) &&
            (DateTime.UtcNow - seen).TotalSeconds < 5)
        {
            Log.LogDebug("Retransmitted INVITE {CallId} skipped.", inviteCallId);
            return;
        }
        if (inviteCallId != null) _recentInvites[inviteCallId] = DateTime.UtcNow;

        string caller = invite.Header.From?.FromURI?.User;
        string dest = Normalize(invite.URI.User);

        bool isPstnDestination = dest.Length == 11 && dest.StartsWith("7");

        // Входящий с транка: провайдер шлёт INVITE, где To — ваш SIPNET-логин.
        string trunkUserDigits = Normalize(_cfg.Trunk.Username);
        bool isTrunkIncoming = !string.IsNullOrEmpty(trunkUserDigits) && dest == trunkUserDigits;

        if (isTrunkIncoming)
        {
            // Звонок с реального номера: направляем на экстеншен из конфига.
            string externalNumber = caller ?? "unknown";
            Log.LogInformation("Incoming PSTN call: {Number} -> ext {Ext}.",
                externalNumber, _cfg.Trunk.IncomingExtension);

            string callee = _cfg.Trunk.IncomingExtension;
            if (!_cfg.Accounts.ContainsKey(callee) || !_registrations.TryGetValue(callee, out var reg) || reg.IsExpired)
            {
                if (_registrations.TryRemove(callee, out _)) SaveRegistrations();
                await _sipTransport.SendResponseAsync(SIPResponse.GetResponse(
                    invite, SIPResponseStatusCodesEnum.NotFound, "Extension not registered"));
                return;
            }

            await BridgeCall(invite, externalNumber, reg.Contact.Replace(";ob", ""), reg.DisplayName, null, null);
            return;
        }

        Log.LogInformation("Incoming call: {Caller} -> {Dest} (from {Remote}).", caller, dest, remote);

        bool isExternalCaller = caller != null && caller.Length == 11 && caller.StartsWith("7");

        string targetUri;
        string authUser = null;
        string authPass = null;
        string displayName = null;

        if (isPstnDestination && !isExternalCaller)
        {
            if (string.IsNullOrWhiteSpace(_cfg.Trunk.Host) || string.IsNullOrWhiteSpace(_cfg.Trunk.Username))
            {
                Log.LogWarning("PSTN call to {Dest}, but trunk is not configured.", dest);
                await _sipTransport.SendResponseAsync(SIPResponse.GetResponse(
                    invite, SIPResponseStatusCodesEnum.ServiceUnavailable, "Trunk not configured"));
                return;
            }
            targetUri = $"sip:{dest}@{_cfg.Trunk.Host}:{_cfg.Trunk.Port}";
            authUser = _cfg.Trunk.Username;
            authPass = _cfg.Trunk.Password;
        }
        else
        {
            string callee = isExternalCaller ? _cfg.Trunk.IncomingExtension : dest;

            if (!_cfg.Accounts.ContainsKey(callee) || !_registrations.TryGetValue(callee, out var reg) ||
                reg.IsExpired)
            {
                if (_registrations.TryRemove(callee, out _)) SaveRegistrations();
                await _sipTransport.SendResponseAsync(SIPResponse.GetResponse(
                    invite, SIPResponseStatusCodesEnum.NotFound, "Extension not registered"));
                return;
            }

            if (caller == callee)
            {
                await _sipTransport.SendResponseAsync(SIPResponse.GetResponse(
                    invite, SIPResponseStatusCodesEnum.BadRequest, "Cannot call yourself"));
                return;
            }

            targetUri = reg.Contact.Replace(";ob", "");
            displayName = reg.DisplayName;
        }

        Log.LogInformation("Second leg target: {Target}.", targetUri);
        await BridgeCall(invite, caller, targetUri, displayName, authUser, authPass);
    }

    // ---------- Мост двух ног (общая логика для внутренних и транковых звонков) ----------

    private static async Task BridgeCall(SIPRequest invite, string caller, string targetUri,
        string displayName, string authUser, string authPass)
    {
        var uaCaller = new SIPUserAgent(_sipTransport, null);
        var uas = uaCaller.AcceptCall(invite);
        uas.Progress(SIPResponseStatusCodesEnum.Trying, null, null, null, null);
        uas.Progress(SIPResponseStatusCodesEnum.Ringing, null, null, null, null);

        var uaCallee = new SIPUserAgent(_sipTransport, null);
        var rtpCallee = new VoIPMediaSession();
        var rtpCaller = new VoIPMediaSession();

        uaCaller.ServerCallCancelled += (pendingUas, cancelReq) =>
        {
            Log.LogInformation("Caller cancelled before answer, cancelling second leg.");
            try { uaCallee.Cancel(); } catch { }
        };

        bool calleeAnswered;
        try
        {
            var fromUser = authUser ?? caller;

            if (!SIPURI.TryParse($"sip:{fromUser}@127.0.0.1:5060", out var fromUri))
                SIPURI.TryParse("sip:unknown@127.0.0.1:5060", out fromUri);
            if (!SIPURI.TryParse(targetUri, out var toUri))
                SIPURI.TryParse("sip:unknown@127.0.0.1:5060", out toUri);

            var fromHeader = new SIPFromHeader(displayName ?? fromUser, fromUri, null);
            var toHeader = new SIPToHeader(toUri.User, toUri, null);

            var callDescriptor = new SIPCallDescriptor(
                authUser,
                authPass,
                targetUri,
                fromHeader.ToString(),
                toHeader.ToString(),
                null, null, null,
                SIPCallDirection.Out,
                null, null, null);

            calleeAnswered = await uaCallee.Call(callDescriptor, rtpCallee);
        }
        catch (Exception excp)
        {
            Log.LogWarning("Second leg call failed: {Message}\n{Stack}", excp.Message, excp.StackTrace);
            calleeAnswered = false;
        }

        if (!calleeAnswered)
        {
            Log.LogWarning("Destination did not answer, rejecting caller leg.");
            await _sipTransport.SendResponseAsync(SIPResponse.GetResponse(
                invite, SIPResponseStatusCodesEnum.BusyHere, "Busy"));
            return;
        }

        await uaCaller.Answer(uas, rtpCaller);
        if (!uaCaller.IsCallActive)
        {
            uaCallee.Hangup();
            return;
        }

        await rtpCaller.Start();
        await rtpCallee.Start();
        BridgeRtp(rtpCaller, rtpCallee);

        if (uaCaller.Dialogue != null) _activeCallIds[uaCaller.Dialogue.CallId] = 1;
        if (uaCallee.Dialogue != null) _activeCallIds[uaCallee.Dialogue.CallId] = 1;

        Log.LogInformation("Call {Caller} -> {Target} established.", caller, targetUri);

        uaCaller.OnCallHungup += dialog =>
        {
            if (dialog != null) _activeCallIds.TryRemove(dialog.CallId, out _);
            Log.LogInformation("Caller hung up.");
            try { uaCallee.Hangup(); } catch { }
        };
        uaCallee.OnCallHungup += dialog =>
        {
            if (dialog != null) _activeCallIds.TryRemove(dialog.CallId, out _);
            Log.LogInformation("Callee hung up.");
            try { uaCaller.Hangup(); } catch { }
        };
    }

    // ---------- Вспомогательное ----------

    private static string Normalize(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return input;
        string digits = new string(input.Where(char.IsDigit).ToArray());
        if (digits.Length == 11 && digits.StartsWith('8'))
            digits = string.Concat("7", digits.AsSpan(1));
        return digits;
    }

    private static void CleanupRegistrations()
    {
        bool changed = false;
        foreach (var kv in _registrations)
        {
            if (kv.Value.IsExpired)
            {
                _registrations.TryRemove(kv.Key, out _);
                changed = true;
                Log.LogInformation("Registration expired for {User}.", kv.Key);
            }
        }
        if (changed) SaveRegistrations();

        foreach (var kv in _recentInvites)
            if ((DateTime.UtcNow - kv.Value).TotalSeconds > 60) _recentInvites.TryRemove(kv.Key, out _);
    }

    private static void BridgeRtp(VoIPMediaSession a, VoIPMediaSession b)
    {
        a.OnRtpPacketReceived += (ep, type, packet) =>
        {
            if (type == SDPMediaTypesEnum.audio)
                b.SendRtpRaw(SDPMediaTypesEnum.audio, packet.Payload,
                    packet.Header.Timestamp, packet.Header.MarkerBit, packet.Header.PayloadType);
        };
        b.OnRtpPacketReceived += (ep, type, packet) =>
        {
            if (type == SDPMediaTypesEnum.audio)
                a.SendRtpRaw(SDPMediaTypesEnum.audio, packet.Payload,
                    packet.Header.Timestamp, packet.Header.MarkerBit, packet.Header.PayloadType);
        };
    }

    private static ILogger AddLogger()
    {
        var serilogLogger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Console()
            .WriteTo.File(@"C:\new\TaskFlow\logs\pbx-sip.log", rollingInterval: RollingInterval.Day)
            .CreateLogger();

        var factory = new SerilogLoggerFactory(serilogLogger);
        SIPSorcery.LogFactory.Set(factory);
        return factory.CreateLogger("TaskFlowPBX");
    }
}
