using System.IO;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Four;

public partial class MainWindow : Window
{
    private Connection? connection;
    private Packet? state;
    private Match? Game => state?.Game;
    private Button activeTab;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FourGame", "login.txt");

    public MainWindow()
    {
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        activeTab = TabChat;
        Field.Selected += PlayColumn;
        Nick.Text = "Игрок" + Random.Shared.Next(1000, 10000);
        try
        {
            if (File.Exists(settings) && File.ReadAllLines(settings) is [string name, string host])
                (Nick.Text, Address.Text) = (name, host);
        }
        catch (IOException) { }
        Loaded += (_, _) => { Nick.Focus(); Nick.SelectAll(); };
        Closing += (_, e) => e.Cancel = !ConfirmLeave();
        Closed += (_, _) => connection?.Dispose();
        timer.Tick += (_, _) => { Notice.Visibility = Visibility.Collapsed; timer.Stop(); };
    }

    private async void SignIn(object sender, RoutedEventArgs e)
    {
        if (connection != null) return;
        Enter.IsEnabled = Nick.IsEnabled = Address.IsEnabled = false;
        LoginStatus.Text = "Подключение…";
        var client = connection = new Connection();
        client.Received += packet => { if (connection == client) Receive(packet); };
        client.Latency += text => { if (connection == client) Ping.Text = text; };
        try
        {
            await client.Open(Address.Text.Trim(), Nick.Text.Trim());
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
                File.WriteAllLines(settings, [Nick.Text.Trim(), Address.Text.Trim()]);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { Toast("Не удалось запомнить ник на этом компьютере."); }
        }
        catch (Exception ex)
        {
            Reset(ex switch
            {
                FormatException or OverflowException or ArgumentOutOfRangeException => "Введите IP или имя сервера и порт, например 127.0.0.1:4040.",
                SocketException or OperationCanceledException => "Сервер недоступен. Проверьте адрес и запустите сервер.",
                _ => ex.Message
            });
        }
        finally { Enter.IsEnabled = Nick.IsEnabled = Address.IsEnabled = true; }
    }

    private void Reset(string error)
    {
        connection?.Dispose();
        connection = null;
        state = null;
        Field.Show(null);
        activeTab = TabChat;
        Ping.Text = Message.Text = "";
        LoginStatus.Text = error;
        Shell.Visibility = Notice.Visibility = Visibility.Collapsed;
        Login.Visibility = Visibility.Visible;
        Nick.Focus();
        Nick.SelectAll();
    }

    private void Toast(string text)
    {
        NoticeText.Text = text;
        Notice.Visibility = Visibility.Visible;
        timer.Stop();
        timer.Start();
    }

    private void Receive(Packet packet)
    {
        switch (packet.Type)
        {
            case "offline": Reset(packet.Text!); return;
            case "error": Toast(packet.Text!); return;
            case "chat":
                if (state == null) return;
                state = state with { Messages = state.Messages!.Concat(packet.Messages!).TakeLast(30).ToArray() };
                if (activeTab != TabChat) TabChat.Content = "Чат •";
                ShowChat();
                return;
            case "state": break;
            default: return;
        }
        var previous = state;
        state = packet;
        Login.Visibility = Visibility.Collapsed;
        Shell.Visibility = Visibility.Visible;
        Online.Text = $"В сети {state.Online}";
        Profile.Text = $"{state.Me!.Name}   ·   {state.Me.Points} очк.";
        LobbyView.Visibility = Visible(Game == null);
        GameView.Visibility = Visible(Game != null);
        if (previous?.Game?.Info.Id != Game?.Info.Id)
        {
            Message.Clear();
            Keyboard.ClearFocus();
            TabChat.Content = "Чат";
        }
        if (Game != null) ShowGame(Game);
        else if (previous?.Game != null || previous == null || !state.Rooms!.SequenceEqual(previous.Rooms!)) ShowRooms();
        Field.Show(Game);
        if (previous == null || previous.Game?.Info.Id != Game?.Info.Id || !previous.Messages!.SequenceEqual(state.Messages!))
            ShowChat();
        ShowTab();
    }

    private static Visibility Visible(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;

    private void ShowRooms()
    {
        Rooms.Children.Clear();
        RoomsTitle.Text = $"Комнаты  ·  {state!.Rooms!.Length}";
        EmptyRooms.Visibility = Visible(state.Rooms.Length == 0);
        foreach (var room in state.Rooms)
        {
            var row = new DockPanel { Margin = new(0,7,2,7) };
            void ActionButton(string text, string type, Brush brush)
            {
                var button = new Button { Content = text, Background = brush, Margin = new(6,0,0,0), Padding = new(12,7,12,7) };
                button.Click += (_, _) => Send(new(type, room.Id));
                DockPanel.SetDock(button, Dock.Right);
                row.Children.Add(button);
            }
            if (room.Yellow == null) ActionButton("Играть", "join", Art.Gold);
            ActionButton("Смотреть", "watch", Art.White);
            var names = new StackPanel();
            names.Children.Add(Label($"№{room.Id}   {room.Red}" + (room.Yellow == null ? "" : $"  /  {room.Yellow}"), 16, true));
            names.Children.Add(Label((room.Yellow == null ? "Ждёт соперника" : "Идёт игра") + $"   ·   Зрители {room.Viewers}", 14, false, "Muted"));
            row.Children.Add(names);
            Rooms.Children.Add(row);
        }
    }

    private void ShowGame(Match m)
    {
        Red.Text = m.Info.Red + (m.Seat == 1 ? " (вы)" : "");
        Yellow.Text = (m.Info.Yellow ?? "Ожидание") + (m.Seat == 2 ? " (вы)" : "");
        GameNo.Text = $"№{m.Info.Id}  ·  {m.Info.Viewers} зр.";
        string winner = m.Winner == 1 ? m.Info.Red : m.Info.Yellow ?? "";
        string result = m.Seat == 0 ? $"Победа · {winner}" : m.Winner == m.Seat ? "Вы победили!" : "Вы проиграли";
        Turn.Text = m.Result switch
        {
            "draw" => "Ничья",
            "cancelled" => "Игрок вышел. Игра отменена",
            "forfeit" => result + " · выход игрока",
            "win" => result,
            _ when m.Turn == 0 => "Ждём второго игрока",
            _ when m.Turn == m.Seat => "Ваш ход · выберите столбец",
            _ => (m.Seat == 0 ? "Зритель · " : "") + "Ходит " + (m.Turn == 1 ? m.Info.Red : m.Info.Yellow)
        };
        Turn.ToolTip = Turn.Text;
        Again.Visibility = Visible(m.Result != null && m.Seat != 0 && !m.Closed);
        Again.IsEnabled = !m.Ready.Contains(state!.Me!.Name);
        Again.Content = !Again.IsEnabled ? "Ждём ответ" : m.Ready.Length == 0 ? "Реванш" : "Принять реванш";
    }

    private TextBlock Label(string text, double size = 16, bool bold = false, string color = "Ink") =>
        new() { Text = text, FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = (Brush)FindResource(color), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = text };

    private void ShowChat()
    {
        Channel.Text = Game == null ? "Общий чат" : $"Чат комнаты №{Game.Info.Id}";
        ChatHelp.Text = Game == null ? "Кто хочет сыграть?" : "Пожелайте друг другу удачи!";
        Messages.Children.Clear();
        ChatEmpty.Visibility = Visible(state!.Messages!.Length == 0);
        foreach (var line in state.Messages)
        {
            var author = Label(line.Name, 14, true, line.Name == state.Me!.Name ? "Blue" : "Muted");
            author.Margin = new(5,9,0,1);
            Messages.Children.Add(author);
            var text = Label(line.Text);
            text.TextWrapping = TextWrapping.Wrap;
            text.Margin = new(5,0,4,5);
            Messages.Children.Add(text);
        }
        ChatScroll.ScrollToEnd();
    }

    private void SwitchTab(object sender, RoutedEventArgs e)
    {
        activeTab = (Button)sender;
        ShowTab();
    }

    private void ShowTab()
    {
        foreach (var tab in new[] { TabChat, TabTop, TabBadges })
            tab.Background = activeTab == tab ? Art.Gold : Brushes.Transparent;
        ChatView.Visibility = Visible(activeTab == TabChat);
        InfoView.Visibility = Visible(activeTab != TabChat);
        if (activeTab == TabChat) { TabChat.Content = "Чат"; return; }
        Details.Children.Clear();
        void Line(string text, int size = 16, bool bold = false, string color = "Ink", int gap = 5)
        {
            var label = Label(text, size, bold, color);
            label.Margin = new(0,gap,0,0);
            if (size > 19) label.FontFamily = (FontFamily)FindResource("TitleFont");
            label.TextWrapping = TextWrapping.Wrap;
            Details.Children.Add(label);
        }
        var me = state!.Me!;
        if (activeTab == TabTop)
        {
            Line("Лучшие игроки",21);
            Line("Победа +3   ·   Ничья +1",16,false,"Muted",8);
            int rank = 0;
            foreach (var player in state.Top!)
            {
                var row = new DockPanel { Margin = new(0,14,0,0) };
                var points = Label($"{player.Points} очк.",16,true);
                DockPanel.SetDock(points, Dock.Right);
                row.Children.Add(points);
                row.Children.Add(Label($"{++rank}.   {player.Name}",16,true,player.Name == me.Name ? "Blue" : "Ink"));
                Details.Children.Add(row);
            }
            if (rank == 0) Line("Здесь появятся результаты первых партий.",16,false,"Muted",24);
        }
        else
        {
            Line("Мои результаты",21);
            Line($"Победы {me.Wins}   ·   Ничьи {me.Draws}",16,false,"Muted",10);
            Line($"Поражения {me.Losses}   ·   Очки {me.Points}",16,false,"Muted");
            Line($"Награды   {me.Earned.Count(x => x)} / 4",21,true,"Ink",30);
            string[] descriptions = ["Выиграть первую партию", "Обыграть компьютер", "Победить за 10 ходов или быстрее", "Выиграть пять партий"];
            for (int i=0; i<4; i++)
            {
                Line(Score.Badges[i] + (me.Earned[i] ? "  •  получено" : ""), 17,true,me.Earned[i] ? "Blue" : "Ink",20);
                Line(descriptions[i],15,false,"Muted");
            }
        }
    }

    private async void Send(Command cmd)
    {
        var client = connection;
        if (client == null) return;
        try { await client.Send(cmd); }
        catch (Exception) { if (connection == client) Reset("Не удалось отправить команду. Войдите снова."); }
    }

    private bool ConfirmLeave() => Game is not { Turn: > 0, Seat: > 0, Moves: >= 2 } ||
        MessageBox.Show(this,"Выход из партии засчитается как поражение. Выйти?", "Четыре в ряд",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void Leave(object sender, RoutedEventArgs e) { if (ConfirmLeave() && Game != null) Send(new("leave",Game.Info.Id)); }
    private void SignOut(object sender, RoutedEventArgs e) { if (ConfirmLeave()) Reset(""); }
    private void Create(object sender, RoutedEventArgs e) => Send(new("create"));
    private void PlayBot(object sender, RoutedEventArgs e) => Send(new("bot"));
    private void Rematch(object sender, RoutedEventArgs e) => Send(new("again",Game!.Info.Id));
    private void PlayColumn(int c)
    {
        if (Game is { Turn: > 0 } m && m.Seat == m.Turn) Send(new("drop",m.Info.Id,c,m.Moves));
    }

    private void Shortcut(object sender, KeyEventArgs e)
    {
        if (Game == null || Message.IsKeyboardFocused || Keyboard.Modifiers != ModifierKeys.None) return;
        if (e.Key is >= Key.D1 and <= Key.D7) { PlayColumn(e.Key - Key.D1); e.Handled = true; }
        if (e.Key is >= Key.NumPad1 and <= Key.NumPad7) { PlayColumn(e.Key - Key.NumPad1); e.Handled = true; }
    }

    private void ChatKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; SendChat(sender,e); }
        if (e.Key == Key.Escape) Keyboard.ClearFocus();
    }

    private void SendChat(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Message.Text)) return;
        Send(new("chat",Game?.Info.Id ?? 0,Text:Message.Text.Trim()));
        Message.Clear();
        Message.Focus();
    }
}
