using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using AgentFrameworkSamples.Services;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Mxc.Sdk.V1;

namespace AgentFrameworkSamples.Examples;

/// <summary>
/// </summary>
internal class Example_16_MXC(IClientFactory clientFactory) : IExample
{
    public string SamplePrompt => "I cannot connect to a website hosted on my other machine at 192.168.1.23 on port 7777, can you tell me why?";
    public async IAsyncEnumerable<object> SendAsync(string prompt)
    {
        using IChatClient chatClient = clientFactory.CreateChatClient();

        AIAgent agent = chatClient.AsAIAgent(
            instructions: "You are a network monitoring agent. The user will ask you to troubleshoot connectivity issues. " +
                          "ICMP ping is not available; use the TCP port check on the ports relevant to the user's problem " +
                          "(e.g. 445 SMB, 3389 RDP, 22 SSH, 80/443 HTTP). A refused connection means the host is up but " +
                          "nothing listens on that port; a timeout means the host is down, unreachable or firewalled.",
            tools: [AIFunctionFactory.Create(CheckTcpPort)]);

        IAsyncEnumerable<AgentResponseUpdate> response = agent.RunStreamingAsync(prompt);
        await foreach (AgentResponseUpdate message in response) yield return message;
    }

        [Description("Checks whether a TCP port on a remote or local host accepts connections")]
    static async Task<string> CheckTcpPort(
        [Description("IP Address of the host to check")] string host,
        [Description("TCP port to connect to, e.g. 22, 80, 443, 445, 3389")] int port)
    {
        if (!IPAddress.TryParse(host, out IPAddress? address))
        {
            return "Error: the host parameter must be a IP address";
        }
        if (port is < 1 or > 65535)
        {
            return "Error: the port must be between 1 and 65535";
        }

        // MXC takes one command line, not an argv list. Only the re-formatted parsed
        // address and a validated int ever reach it, never the raw model input.
        // Scope IDs (fe80::1%12) are dropped to keep that guarantee.
        if (address.IsIPv6LinkLocal) address = new IPAddress(address.GetAddressBytes());
        string ip = address.ToString();
        string prefix = address.AddressFamily == AddressFamily.InterNetwork ? "32" : "128";

        string script =
            $"$c = New-Object System.Net.Sockets.TcpClient; " +
            $"try {{ if ($c.ConnectAsync('{ip}', {port}).Wait(3000)) {{ 'TCP {port}: OPEN' }} else {{ 'TCP {port}: TIMEOUT (no answer in 3s)'; exit 2 }} }} " +
            $"catch {{ 'TCP {port}: ' + $_.Exception.GetBaseException().Message; exit 1 }} " +
            $"finally {{ $c.Dispose() }}";

        var request = new ContainerRequest(
            $"\"C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe\" -NoProfile -NonInteractive -Command \"{script}\"")
        {
            Containment = new Containment.Process(),
            Filesystem = new FilesystemPolicy(),
            Network = new NetworkPolicy
            {
                Egress = new NetworkEgressPolicy
                {
                    Default = NetworkAction.Deny,
                    Allow =
                    [
                        new NetworkRulePolicy
                        {
                            To = [new NetworkPeerPolicy($"{ip}/{prefix}")],
                            Ports = [new NetworkPortPolicy { Protocol = NetworkProtocol.Tcp, Port = (ushort)port }],
                        },
                    ],
                },
                Ingress = new NetworkIngressPolicy
                {
                    // Private-network addresses need the bidirectional
                    // privateNetworkClientServer capability, granted only when
                    // ingress.default is "allow". Egress stays pinned by the rule above.
                    Default = IsPrivate(address) ? NetworkAction.Allow : NetworkAction.Deny,
                    HostLoopback = NetworkAction.Deny,
                },
            },
            Ui = new UiPolicy { Disable = true, Clipboard = ClipboardPolicy.None },
            TimeoutMs = 30_000, // RunAsync cancellation doesn't kill the workload: bound it here.
        };

        try
        {
            ExecutionResult result = await MxcContainer.RunAsync(request);
            if (result.TimedOut) return "Error: timed out.";

            string warnings = result.Warnings.Count > 0
                ? $"\nMXC WARNINGS:\n{string.Join('\n', result.Warnings)}"
                : "";
            return $"Exit code: {result.ExitCode}; STDOUT: {result.Stdout}; STDERR: {result.Stderr}{warnings}";
        }
        catch (MxcException ex)
        {
            return $"Error: sandbox failure [{ex.Code}]: {ex.Message}";
        }
    }

    // RFC 1918, CGNAT, link-local and IPv6 ULA/link-local/site-local ranges.
    static bool IsPrivate(IPAddress a)
    {
        if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
        if (a.AddressFamily == AddressFamily.InterNetworkV6)
            return a.IsIPv6LinkLocal || a.IsIPv6SiteLocal || a.IsIPv6UniqueLocal;

        byte[] b = a.GetAddressBytes();
        return b[0] == 10
            || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254)
            || (b[0] == 100 && b[1] >= 64 && b[1] <= 127);
    }

}