using System.IO;
using System.Net.Sockets;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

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
        if (Screens.Primary is { } screen)
        {
            MaxWidth = screen.WorkingArea.Width / screen.Scaling;
            MaxHeight = screen.WorkingArea.Height / screen.Scaling - 32;
        }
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
        Closing += OnClosing;
        Closed += (_, _) => connection?.Dispose();
        timer.Tick += (_, _) => { Notice.IsVisible = false; timer.Stop(); };
    }

    private void RandomName(object? sender, RoutedEventArgs e)
    {
        string[] names = ["Комета", "Енот", "Искра", "Пиксель", "Филин", "Манго", "Вихрь", "Панда", "Шмель"];
        Nick.Text = names[Random.Shared.Next(names.Length)] + Random.Shared.Next(10, 100);
        Nick.Focus();
        Nick.SelectAll();
    }

    private async void SignIn(object? sender, RoutedEventArgs e)
    {
        if (connection != null) return;
        Dice.IsEnabled = Enter.IsEnabled = Nick.IsEnabled = Address.IsEnabled = false;
        LoginStatus.IsVisible = false;
        LoginTitle.Text = "Подключение…";
        var client = connection = new Connection();
        client.Received += packet => { if (connection == client) Receive(packet); };
        client.Latency += text => { if (connection == client) Ping.Text = text; };
        try
        {
            await client.Open((Address.Text ?? "").Trim(), (Nick.Text ?? "").Trim());
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
                File.WriteAllLines(settings, [(Nick.Text ?? "").Trim(), (Address.Text ?? "").Trim()]);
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
        finally { LoginTitle.Text = "Войти в лобби"; Dice.IsEnabled = Enter.IsEnabled = Nick.IsEnabled = Address.IsEnabled = true; }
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
        LoginStatus.IsVisible = error.Length > 0;
        Background = Art.Blue;
        Shell.IsVisible = Notice.IsVisible = false;
        Cover.IsVisible = Login.IsVisible = true;
        Nick.Focus();
        Nick.SelectAll();
    }

    private void Toast(string text)
    {
        NoticeText.Text = text;
        Notice.IsVisible = true;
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
        Background = Art.Cream;
        Cover.IsVisible = Login.IsVisible = false;
        Shell.IsVisible = true;
        Online.Text = $"В сети {state.Online}";
        Profile.Text = $"{state.Me!.Name}   ·   {state.Me.Points} очк.";
        LobbyView.IsVisible = Game == null;
        GameView.IsVisible = Game != null;
        if (previous?.Game?.Info.Id != Game?.Info.Id)
        {
            Message.Clear();
            FocusManager?.ClearFocus();
            TabChat.Content = "Чат";
        }
        if (Game != null) ShowGame(Game);
        else if (previous?.Game != null || previous == null || !state.Rooms!.SequenceEqual(previous.Rooms!)) ShowRooms();
        Field.Show(Game);
        if (previous == null || previous.Game?.Info.Id != Game?.Info.Id || !previous.Messages!.SequenceEqual(state.Messages!))
            ShowChat();
        ShowTab();
    }

    private void ShowRooms()
    {
        Rooms.Children.Clear();
        RoomsTitle.Text = state!.Rooms!.Length.ToString();
        EmptyRooms.IsVisible = state.Rooms.Length == 0;
        foreach (var room in state.Rooms)
        {
            var row = new DockPanel { Margin = new(0,7,2,7) };
            void ActionButton(string text, string type, IBrush brush)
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
        GameNo.Text = $"Игра №{m.Info.Id}";
        Viewers.Text = $"Зрители {m.Info.Viewers}";
        int active = m.Result == null ? m.Turn : m.Winner;
        RedSeat.Background = active == 1 ? Art.Color("#FFD9D3") : Brushes.Transparent;
        YellowSeat.Background = active == 2 ? Art.Color("#FFE695") : Brushes.Transparent;
        RedSeat.BorderBrush = active == 1 ? Art.Ink : Brushes.Transparent;
        YellowSeat.BorderBrush = active == 2 ? Art.Ink : Brushes.Transparent;
        ToolTip.SetTip(Red, Red.Text);
        ToolTip.SetTip(Yellow, Yellow.Text);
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
        ToolTip.SetTip(Turn, Turn.Text);
        Again.IsVisible = m.Result != null && m.Seat != 0 && !m.Closed;
        Again.IsEnabled = !m.Ready.Contains(state!.Me!.Name);
        Again.Content = !Again.IsEnabled ? "Ждём ответ" : m.Ready.Length == 0 ? "Реванш" : "Принять реванш";
    }

    private TextBlock Label(string text, double size = 16, bool bold = false, string color = "Ink")
    {
        var label = new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
            Foreground = (IBrush)this.FindResource(color)!, TextTrimming = TextTrimming.CharacterEllipsis };
        ToolTip.SetTip(label, text);
        return label;
    }

    private void ShowChat()
    {
        Channel.Text = Game == null ? "Общий чат" : $"Чат комнаты №{Game.Info.Id}";
        ChatHelp.Text = Game == null ? "Кто хочет сыграть?" : "Пожелайте друг другу удачи!";
        Messages.Children.Clear();
        ChatEmpty.IsVisible = state!.Messages!.Length == 0;
        foreach (var line in state.Messages)
        {
            bool mine = line.Name == state.Me!.Name;
            var author = Label(line.Name, 14, true, mine ? "Blue" : "Muted");
            var text = Label(line.Text);
            text.TextWrapping = TextWrapping.Wrap;
            text.LineHeight = 21;
            Messages.Children.Add(new Border
            {
                Margin = new(4,4,4,6), Padding = new(13,9), MaxWidth = 272,
                Background = Art.Color(mine ? "#E9E7FF" : "#F2F0EA"),
                CornerRadius = mine ? new(14,14,3,14) : new(14,14,14,3),
                HorizontalAlignment = mine ? Avalonia.Layout.HorizontalAlignment.Right : Avalonia.Layout.HorizontalAlignment.Left,
                Child = new StackPanel { Spacing = 3, Children = { author, text } }
            });
        }
        Dispatcher.UIThread.Post(ChatScroll.ScrollToEnd, DispatcherPriority.Loaded);
    }

    private void SwitchTab(object? sender, RoutedEventArgs e)
    {
        activeTab = (Button)sender!;
        ShowTab();
    }

    private void ShowTab()
    {
        foreach (var tab in new[] { TabChat, TabTop, TabBadges })
            tab.Background = activeTab == tab ? Art.Gold : Brushes.Transparent;
        ChatView.IsVisible = activeTab == TabChat;
        InfoView.IsVisible = activeTab != TabChat;
        if (activeTab == TabChat) { TabChat.Content = "Чат"; return; }
        Details.Children.Clear();
        void Line(string text, int size = 16, bool bold = false, string color = "Ink", int gap = 5)
        {
            var label = Label(text, size, bold, color);
            label.Margin = new(0,gap,0,0);
            if (size > 19) label.FontFamily = (FontFamily)this.FindResource("TitleFont")!;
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
                rank++;
                bool mine = player.Name == me.Name;
                var row = new DockPanel();
                var points = Label($"{player.Points} очк.",15,true);
                points.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
                DockPanel.SetDock(points, Dock.Right);
                row.Children.Add(points);
                var number = Label(rank.ToString(),14,true);
                number.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
                number.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
                row.Children.Add(new Border
                {
                    Width = 27, Height = 27, CornerRadius = new(14), Margin = new(0,0,10,0),
                    Background = rank switch { 1 => Art.Gold, 2 => Art.Pale, 3 => Art.Color("#FFC7A3"), _ => Brushes.Transparent },
                    Child = number
                });
                var name = Label(player.Name,16,true,mine ? "Blue" : "Ink");
                name.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
                row.Children.Add(name);
                Details.Children.Add(new Border
                {
                    Child = row, CornerRadius = new(10), Padding = new(7,5), Margin = new(0,rank == 1 ? 14 : 3,0,0),
                    Background = mine ? Art.Color("#EDEBFF") : Brushes.Transparent
                });
            }
            if (rank == 0) Line("Здесь появятся результаты первых партий.",16,false,"Muted",24);
        }
        else
        {
            Line("Мои результаты",21);
            var stats = new Avalonia.Controls.Primitives.UniformGrid { Rows = 1, Margin = new(0,14,0,0) };
            foreach (var (title, value) in new[] { ("Победы",me.Wins), ("Ничьи",me.Draws), ("Поражения",me.Losses), ("Очки",me.Points) })
            {
                var number = Label(value.ToString(),22,true,title == "Очки" ? "Blue" : "Ink");
                var caption = Label(title,13,false,"Muted");
                number.TextAlignment = caption.TextAlignment = TextAlignment.Center;
                stats.Children.Add(new StackPanel { Spacing = 5, Children = { number, caption } });
            }
            Details.Children.Add(stats);
            Line($"Награды   {me.Earned.Count(x => x)} / 4",21,true,"Ink",27);
            string[] descriptions = ["Выиграть первую партию", "Обыграть компьютер", "Победить за 10 ходов или быстрее", "Выиграть пять партий"];
            for (int i=0; i<4; i++)
            {
                bool earned = me.Earned[i];
                var row = new DockPanel { Margin = new(0,19,0,0) };
                row.Children.Add(new Medal { Width = 42, Height = 49, Margin = new(0,0,13,0), Award = i, Earned = earned });
                var label = Label(Score.Badges[i] + (earned ? "  ✓" : ""),17,true,earned ? "Blue" : "Ink");
                var description = Label(descriptions[i],15,false,"Muted");
                description.TextWrapping = TextWrapping.Wrap;
                row.Children.Add(new StackPanel { Spacing = 5, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                    Children = { label, description } });
                Details.Children.Add(row);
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

    private bool NeedsConfirmation => Game is { Turn: > 0, Seat: > 0, Moves: >= 2 };
    private bool closingConfirmed;

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (closingConfirmed || !NeedsConfirmation) return;
        e.Cancel = true;
        if (await ConfirmLeave())
        {
            closingConfirmed = true;
            Close();
        }
    }

    private async Task<bool> ConfirmLeave()
    {
        if (!NeedsConfirmation) return true;
        var stay = new Button { Content = "Остаться", IsCancel = true, IsDefault = true, Background = Art.Gold };
        var leave = new Button { Content = "Выйти" };
        var dialog = new Window
        {
            Title = "Четыре в ряд", WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false, SizeToContent = SizeToContent.WidthAndHeight, Background = Art.Cream,
            Content = new StackPanel
            {
                Margin = new Thickness(24), Spacing = 20,
                Children =
                {
                    new TextBlock { Text = "Выход из партии засчитается как поражение. Выйти?", FontSize = 16 },
                    new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 12,
                        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, Children = { leave, stay } }
                }
            }
        };
        leave.Click += (_, _) => dialog.Close(true);
        stay.Click += (_, _) => dialog.Close(false);
        return await dialog.ShowDialog<bool>(this);
    }

    private async void Leave(object? sender, RoutedEventArgs e)
    {
        if (await ConfirmLeave() && Game != null) Send(new("leave",Game.Info.Id));
    }

    private async void SignOut(object? sender, RoutedEventArgs e)
    {
        if (await ConfirmLeave()) Reset("");
    }

    private void Create(object? sender, RoutedEventArgs e) => Send(new("create"));
    private void PlayBot(object? sender, RoutedEventArgs e) => Send(new("bot"));
    private void Rematch(object? sender, RoutedEventArgs e) => Send(new("again",Game!.Info.Id));
    private void PlayColumn(int c)
    {
        if (Game is { Turn: > 0 } m && m.Seat == m.Turn) Send(new("drop",m.Info.Id,c,m.Moves));
    }

    private void Shortcut(object? sender, KeyEventArgs e)
    {
        if (Game == null || Message.IsFocused || e.KeyModifiers != KeyModifiers.None) return;
        if (e.Key is >= Key.D1 and <= Key.D7) { PlayColumn(e.Key - Key.D1); e.Handled = true; }
        if (e.Key is >= Key.NumPad1 and <= Key.NumPad7) { PlayColumn(e.Key - Key.NumPad1); e.Handled = true; }
    }

    private void ChatKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; SendChat(sender,e); }
        if (e.Key == Key.Escape) FocusManager?.ClearFocus();
    }

    private void SendChat(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Message.Text)) return;
        Send(new("chat",Game?.Info.Id ?? 0,Text:Message.Text.Trim()));
        Message.Clear();
        Message.Focus();
    }
}
