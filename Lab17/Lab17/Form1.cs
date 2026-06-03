using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Lab17
{
    public partial class Form1 : Form
    {
        TextBox txtUserName, txtMessage;
        RichTextBox txtChat;
        Button btnStartServer, btnConnect, btnSend;
 
        bool isServer = false;
        TcpListener tcpListener;
        List<ConnectedClient> clients = new List<ConnectedClient>();

        TcpClient tcpClient;
        NetworkStream clientStream;

        public Form1()
        {
            InitializeComponent(); 
            InitUI();
            this.FormClosing += Form1_FormClosing;
        }

        private void InitUI()
        {
            this.Text = "TCP Чат";
            this.Size = new Size(470, 500);
            this.StartPosition = FormStartPosition.CenterScreen;

            Label lblName = new Label() { Text = "Ім'я:", Left = 10, Top = 15, Width = 40 };
            txtUserName = new TextBox() { Left = 50, Top = 12, Width = 100, Text = "User" + new Random().Next(10, 99) };

            btnStartServer = new Button() { Text = "Створити сервер", Left = 160, Top = 10, Width = 130, BackColor = Color.LightGreen };
            btnStartServer.Click += BtnStartServer_Click;

            btnConnect = new Button() { Text = "Підключитися", Left = 300, Top = 10, Width = 130, BackColor = Color.LightBlue };
            btnConnect.Click += BtnConnect_Click;

            txtChat = new RichTextBox() { Left = 10, Top = 45, Width = 420, Height = 300, ReadOnly = true, BackColor = Color.White };

            txtMessage = new TextBox() { Left = 10, Top = 360, Width = 310, Height = 80, Multiline = true };

            btnSend = new Button() { Text = "Відправити", Left = 330, Top = 360, Width = 100, Height = 80, Enabled = false };
            btnSend.Click += BtnSend_Click;

            this.Controls.AddRange(new Control[] { lblName, txtUserName, btnStartServer, btnConnect, txtChat, txtMessage, btnSend });
        }

        private void Log(string msg)
        {
            if (this.InvokeRequired)
            {
                this.Invoke(new Action<string>(Log), msg);
                return;
            }
            txtChat.AppendText($"[{DateTime.Now.ToShortTimeString()}] {msg}\n");
            txtChat.ScrollToCaret();
        }

        private void BtnStartServer_Click(object sender, EventArgs e)
        {
            try
            {
                isServer = true;
                tcpListener = new TcpListener(IPAddress.Any, 8888);
                tcpListener.Start();
                Log("Сервер запущено. Очікування підключень...");

                btnStartServer.Enabled = false;
                btnConnect.Enabled = false;
                txtUserName.Enabled = false;

                Task.Run(() => ListenForClients());
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void ListenForClients()
        {
            try
            {
                while (true)
                {
                    TcpClient client = tcpListener.AcceptTcpClient();
                    ConnectedClient connectedClient = new ConnectedClient(client, this);
                    clients.Add(connectedClient);
                    Task.Run(() => connectedClient.Process());
                }
            }
            catch { }
        }

        public void BroadcastMessage(string message, string id)
        {
            byte[] data = Encoding.Unicode.GetBytes(message);
            foreach (var client in clients)
            {
                if (client.Id != id) 
                {
                    try { client.Stream.Write(data, 0, data.Length); } catch { }
                }
            }
            Log(message);
        }

        public void RemoveConnection(string id)
        {
            var client = clients.Find(c => c.Id == id);
            if (client != null) clients.Remove(client);
        }

        public class ConnectedClient
        {
            public string Id { get; private set; }
            public NetworkStream Stream { get; private set; }
            string userName;
            TcpClient client;
            Form1 serverForm;

            public ConnectedClient(TcpClient tcpClient, Form1 server)
            {
                Id = Guid.NewGuid().ToString();
                client = tcpClient;
                serverForm = server;
                Stream = client.GetStream();
            }

            public void Process()
            {
                try
                {
                    string message = GetMessage();
                    userName = message;
                    message = userName + " увійшов(ла) в чат";
                    serverForm.BroadcastMessage(message, this.Id);

                    while (true) 
                    {
                        try
                        {
                            message = GetMessage();
                            message = $"{userName}: {message}";
                            serverForm.BroadcastMessage(message, this.Id);
                        }
                        catch
                        {
                            message = $"{userName} покинув(ла) чат";
                            serverForm.BroadcastMessage(message, this.Id);
                            break;
                        }
                    }
                }
                catch { }
                finally
                {
                    serverForm.RemoveConnection(this.Id);
                    Close();
                }
            }

            private string GetMessage()
            {
                byte[] data = new byte[64];
                StringBuilder builder = new StringBuilder();
                int bytes = 0;
                do
                {
                    bytes = Stream.Read(data, 0, data.Length);
                    builder.Append(Encoding.Unicode.GetString(data, 0, bytes));
                } while (Stream.DataAvailable);
                return builder.ToString();
            }

            protected internal void Close()
            {
                if (Stream != null) Stream.Close();
                if (client != null) client.Close();
            }
        }


        private void BtnConnect_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtUserName.Text)) return;
            try
            {
                tcpClient = new TcpClient();
                tcpClient.Connect("127.0.0.1", 8888);
                clientStream = tcpClient.GetStream();

                string message = txtUserName.Text;
                byte[] data = Encoding.Unicode.GetBytes(message);
                clientStream.Write(data, 0, data.Length);

                Task.Run(() => ReceiveMessage());

                Log($"Ласкаво просимо, {txtUserName.Text}!");

                btnStartServer.Enabled = false;
                btnConnect.Enabled = false;
                txtUserName.Enabled = false;
                btnSend.Enabled = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Помилка підключення! Спочатку потрібно створити сервер.\n" + ex.Message);
            }
        }

        private void BtnSend_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtMessage.Text)) return;
            try
            {
                byte[] data = Encoding.Unicode.GetBytes(txtMessage.Text);
                clientStream.Write(data, 0, data.Length);
                Log($"Ви: {txtMessage.Text}");
                txtMessage.Clear();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void Form1_Load(object sender, EventArgs e)
        {

        }

        private void ReceiveMessage()
        {
            try
            {
                while (true)
                {
                    byte[] data = new byte[64];
                    StringBuilder builder = new StringBuilder();
                    int bytes = 0;
                    do
                    {
                        bytes = clientStream.Read(data, 0, data.Length);
                        builder.Append(Encoding.Unicode.GetString(data, 0, bytes));
                    } while (clientStream.DataAvailable);

                    string message = builder.ToString();
                    Log(message);
                }
            }
            catch
            {
                Log("З'єднання перервано!");
                Disconnect();
            }
        }

        private void Disconnect()
        {
            if (clientStream != null) clientStream.Close();
            if (tcpClient != null) tcpClient.Close();
            if (tcpListener != null) tcpListener.Stop();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            Disconnect();
            Environment.Exit(0);
        }
    }
}