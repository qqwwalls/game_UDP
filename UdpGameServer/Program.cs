using System.Net;
using System.Net.Sockets;
using System.Text;

namespace UdpGameServer;

class ClientState
{
    public IPEndPoint EndPoint { get; set; } = new(IPAddress.Any, 0);
    public string Name { get; set; } = string.Empty;
    public int SecretNumber { get; set; }
    public int Attempts { get; set; }
}

class Program
{
    private const int Port = 5000;
    private const int MaxAttempts = 10;

    static readonly UdpClient Server = new(Port);
    static readonly Random Random = new();

    static readonly string[] Commands =
    [
        "JOIN:<ім'я>",
        "GUESS:<число>",
        "LIST",
        "EXIT",
        "QUIT"
    ];

    // Ключ = "ip:port", значення = стан клієнта.
    static readonly Dictionary<string, ClientState> _clients = new();

    static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine($"Сервер запущено на порту {Port}...");

        while (true)
        {
            IPEndPoint remoteEP = new(IPAddress.Any, 0);
            byte[] data = Server.Receive(ref remoteEP);
            string message = Encoding.UTF8.GetString(data).Trim();
            string key = remoteEP.ToString();

            Console.WriteLine($"[{key}] -> {message}");

            HandleMessage(key, remoteEP, message);
        }
    }

    static void HandleMessage(string key, IPEndPoint ep, string message)
    {
        if (IsExitCommand(message))
        {
            ExitClient(key, ep);
            return;
        }

        if (message.StartsWith("JOIN:", StringComparison.OrdinalIgnoreCase))
        {
            JoinClient(key, ep, message);
            return;
        }

        if (!_clients.TryGetValue(key, out ClientState? client))
        {
            Send(ep, "ERROR:Спочатку відправ JOIN:<ім'я>");
            return;
        }

        if (message.StartsWith("GUESS:", StringComparison.OrdinalIgnoreCase))
        {
            CheckGuess(ep, client, message);
            return;
        }

        if (message.Equals("LIST", StringComparison.OrdinalIgnoreCase))
        {
            SendClientList(ep);
            return;
        }

        Send(ep, $"ERROR:Невідома команда. Доступні команди: {string.Join(", ", Commands)}");
    }

    static void JoinClient(string key, IPEndPoint ep, string message)
    {
        string name = message[5..].Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            Send(ep, "ERROR:Ім'я не може бути порожнім");
            return;
        }

        if (_clients.ContainsKey(key))
        {
            Send(ep, "INFO:Ви вже зареєстровані!");
            return;
        }

        int secret = GenerateSecretNumber();
        _clients[key] = new ClientState
        {
            EndPoint = ep,
            SecretNumber = secret,
            Attempts = 0,
            Name = name
        };

        Console.WriteLine($"  >> Зареєстровано: {name}, загадане число: {secret}");
        Send(ep, $"WELCOME:{name}|Я загадав число від 1 до 100. Вгадуй! Є {MaxAttempts} спроб.");
    }

    static void CheckGuess(IPEndPoint ep, ClientState client, string message)
    {
        if (!int.TryParse(message[6..].Trim(), out int guess))
        {
            Send(ep, "ERROR:Введи число!");
            return;
        }

        if (guess < 1 || guess > 100)
        {
            Send(ep, "ERROR:Число має бути від 1 до 100");
            return;
        }

        client.Attempts++;

        if (guess == client.SecretNumber)
        {
            Send(ep, $"WIN:Вгадав за {client.Attempts} спроб!");
            StartNewGame(client);
            Console.WriteLine($"  >> {client.Name} вгадав! Нове число: {client.SecretNumber}");
            return;
        }

        if (client.Attempts >= MaxAttempts)
        {
            int oldSecret = client.SecretNumber;
            Send(ep, $"GAMEOVER:Спроби закінчилися. Загадане число було {oldSecret}. Нова гра почалась!");
            StartNewGame(client);
            Console.WriteLine($"  >> {client.Name} використав 10 спроб. Нове число: {client.SecretNumber}");
            return;
        }

        string hint = guess < client.SecretNumber ? "БІЛЬШЕ" : "МЕНШЕ";
        Send(ep, $"HINT:{hint}|Спроба {client.Attempts}/{MaxAttempts}");
    }

    static void SendClientList(IPEndPoint ep)
    {
        string list = string.Join(", ", _clients.Values.Select(client => client.Name));
        Send(ep, $"LIST:{list}");
    }

    static void ExitClient(string key, IPEndPoint ep)
    {
        if (_clients.Remove(key, out ClientState? client))
        {
            Console.WriteLine($"  >> {client.Name} відключився.");
        }

        Send(ep, "BYE:До побачення!");
    }

    static bool IsExitCommand(string message)
    {
        return message.Equals("EXIT", StringComparison.OrdinalIgnoreCase)
            || message.Equals("QUIT", StringComparison.OrdinalIgnoreCase);
    }

    static void StartNewGame(ClientState client)
    {
        client.SecretNumber = GenerateSecretNumber();
        client.Attempts = 0;
    }

    static int GenerateSecretNumber()
    {
        return Random.Next(1, 101);
    }

    static void Send(IPEndPoint ep, string message)
    {
        byte[] data = Encoding.UTF8.GetBytes(message);
        Server.Send(data, data.Length, ep);
    }
}
