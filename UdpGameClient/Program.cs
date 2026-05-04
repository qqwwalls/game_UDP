using System.Net;
using System.Net.Sockets;
using System.Text;

namespace UdpGameClient;

class Program
{
    static readonly UdpClient Client = new();
    static readonly IPEndPoint ServerEP = new(IPAddress.Parse("127.0.0.1"), 5000);
    static volatile bool _running = true;

    static void Main()
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;

        Console.Write("Enter your name: ");
        string? nameInput = Console.ReadLine();
        if (nameInput is null)
        {
            return;
        }

        string name = nameInput.Trim();

        while (string.IsNullOrWhiteSpace(name))
        {
            Console.Write("Name cannot be empty. Enter your name: ");
            nameInput = Console.ReadLine();
            if (nameInput is null)
            {
                return;
            }

            name = nameInput.Trim();
        }

        Thread receiveThread = new(Receive)
        {
            IsBackground = true
        };
        receiveThread.Start();

        Send($"JOIN:{name}");

        while (_running)
        {
            string? rawInput = Console.ReadLine();
            if (rawInput is null)
            {
                Send("EXIT");
                receiveThread.Join(1000);
                _running = false;
                Client.Close();
                break;
            }

            string input = rawInput.Trim();
            if (string.IsNullOrEmpty(input))
            {
                continue;
            }

            if (IsExitInput(input))
            {
                Send("EXIT");
                receiveThread.Join(1000);
                _running = false;
                Client.Close();
                break;
            }

            if (input.Equals("list", StringComparison.OrdinalIgnoreCase))
            {
                Send("LIST");
                continue;
            }

            if (int.TryParse(input, out _))
            {
                Send($"GUESS:{input}");
            }
            else
            {
                Send(input);
            }
        }
    }

    static void Receive()
    {
        IPEndPoint ep = new(IPAddress.Any, 0);

        while (_running)
        {
            try
            {
                byte[] data = Client.Receive(ref ep);
                string msg = Encoding.UTF8.GetString(data);
                HandleResponse(msg);
            }
            catch (SocketException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (InvalidOperationException)
            {
                break;
            }
        }
    }

    static void HandleResponse(string msg)
    {
        string[] parts = msg.Split(':', 2);
        string code = parts[0];
        string body = parts.Length > 1 ? parts[1] : "";

        switch (code)
        {
            case "WELCOME":
                string[] welcome = body.Split('|', 2);
                Console.WriteLine($"\nПривіт, {welcome[0]}! {GetPart(welcome, 1)}");
                Console.WriteLine("Введи число від 1 до 100:");
                break;

            case "HINT":
                string[] hint = body.Split('|', 2);
                Console.WriteLine($"Має бути {hint[0]} ({GetPart(hint, 1)})");
                break;

            case "WIN":
                Console.WriteLine($"\n{body}");
                Console.WriteLine("Нова гра! Введи число від 1 до 100:");
                break;

            case "GAMEOVER":
                Console.WriteLine($"\n{body}");
                Console.WriteLine("Введи число від 1 до 100:");
                break;

            case "LIST":
                Console.WriteLine($"Гравці онлайн: {body}");
                break;

            case "INFO":
                Console.WriteLine(body);
                break;

            case "BYE":
                Console.WriteLine(body);
                _running = false;
                Client.Close();
                break;

            case "ERROR":
                Console.WriteLine(body);
                break;

            default:
                Console.WriteLine($"[server]: {msg}");
                break;
        }
    }

    static string GetPart(string[] parts, int index)
    {
        return parts.Length > index ? parts[index] : "";
    }

    static bool IsExitInput(string input)
    {
        return input.Equals("q", StringComparison.OrdinalIgnoreCase)
            || input.Equals("quit", StringComparison.OrdinalIgnoreCase)
            || input.Equals("exit", StringComparison.OrdinalIgnoreCase);
    }

    static void Send(string message)
    {
        byte[] data = Encoding.UTF8.GetBytes(message);
        Client.Send(data, data.Length, ServerEP);
    }
}
