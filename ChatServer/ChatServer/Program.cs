using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

internal class Server
{
    private static readonly List<TcpClient> clients = new List<TcpClient>();
    private static readonly object clientsLock = new object();
    private static TcpListener server;

    private static void Main(string[] args)
    {
        int port = 12345;
        server = new TcpListener(IPAddress.Any, port);
        server.Start();
        Console.WriteLine("Servidor iniciado...");

        while (true)
        {
            TcpClient client = server.AcceptTcpClient();
            lock (clientsLock) clients.Add(client);
            Console.WriteLine("Novo cliente conectado");

            Thread clientThread = new Thread(HandleClient) { IsBackground = true };
            clientThread.Start(client);
        }
    }

    private static void HandleClient(object obj)
    {
        TcpClient client = (TcpClient)obj;
        NetworkStream stream = client.GetStream();
        byte[] buffer = new byte[4096];
        var sb = new StringBuilder();

        try
        {
            int byteCount;
            while ((byteCount = stream.Read(buffer, 0, buffer.Length)) != 0)
            {
                sb.Append(Encoding.UTF8.GetString(buffer, 0, byteCount));
                string data = sb.ToString();

                int idx;
                while ((idx = data.IndexOf('\n')) >= 0)
                {
                    string line = data.Substring(0, idx).TrimEnd('\r');
                    data = data.Substring(idx + 1);

                    if (string.IsNullOrEmpty(line)) continue;

                    // Loga a mensagem criptografada (uma por linha)
                    Console.WriteLine("Mensagem criptografada recebida: " + line);

                    // Repassa a linha completa (reaplica \n)
                    BroadcastMessage(line);
                }

                sb.Clear();
                sb.Append(data);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Erro ao lidar com cliente: " + ex.Message);
        }
        finally
        {
            lock (clientsLock) clients.Remove(client);
            try { client.Close(); } catch { }
            Console.WriteLine("Cliente desconectado");
        }
    }

    private static void BroadcastMessage(string encryptedLine)
    {
        // garante newline no final
        if (!encryptedLine.EndsWith("\n")) encryptedLine += "\n";
        byte[] buffer = Encoding.UTF8.GetBytes(encryptedLine);

        lock (clientsLock)
        {
            // Faz broadcast para TODOS (incluindo o remetente)
            for (int i = clients.Count - 1; i >= 0; i--)
            {
                TcpClient c = clients[i];
                try
                {
                    if (!c.Connected) { clients.RemoveAt(i); continue; }
                    NetworkStream s = c.GetStream();
                    s.Write(buffer, 0, buffer.Length);
                }
                catch
                {
                    // remove clientes problemáticos
                    try { c.Close(); } catch { }
                    clients.RemoveAt(i);
                }
            }
        }
    }
}
