using Common2;
using HtmlAgilityPack;
using Newtonsoft.Json;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Parser
{
    internal class Program
    {
        public static float TimeUpdate = 60;
        public static int Month = 1;
        static string Url = "https://prk.perm.ru/novosti-i-sobytiya";
        static List<News> News = new List<News>();

        public static string DebugFile = "debug.txt";
        static Stream StreamFile = File.Create(DebugFile);
        static TextWriterTraceListener WriterTraceListener = new TextWriterTraceListener(StreamFile);

        static System.Timers.Timer Timer;

        static void Main(string[] args)
        {
            Trace.Listeners.Add(WriterTraceListener);
            Trace.AutoFlush = true;

            Console.Write("Введите частоту обновления новостей: ");
            string timeUpdate = Console.ReadLine();
            if (String.IsNullOrEmpty(timeUpdate) == false)
                TimeUpdate = Convert.ToInt32(timeUpdate);

            Console.Write("Введите период новостей: ");
            string period = Console.ReadLine();
            if (String.IsNullOrEmpty(period) == false)
                Month = Convert.ToInt32(period);

            SyncGetContent();

            Timer = new System.Timers.Timer(TimeUpdate * 1000);
            Timer.Elapsed += TimerTick;
            Timer.Start();

            StartServer();

            Console.Read();
            Trace.Flush();
        }

        public static void StartServer()
        {
            IPEndPoint EndPoint = new IPEndPoint(
                IPAddress.Parse("127.0.0.1"), 5000);

            Socket sListener = new Socket(
                AddressFamily.InterNetwork,
                SocketType.Stream,
                ProtocolType.Tcp);
            sListener.Bind(EndPoint);
            sListener.Listen(10);

            while (true)
            {
                Socket Handler = sListener.Accept();
                byte[] buffer = new byte[10485760];
                int BufferLength = Handler.Receive(buffer);
                string Message = Encoding.UTF8.GetString(buffer);
                Command command = JsonConvert.DeserializeObject<Command>(Message);

                if (command.Message == "start")
                {
                    string Response = JsonConvert.SerializeObject(News);
                    buffer = Encoding.UTF8.GetBytes(Response);
                    Handler.Send(buffer);
                }
            }
        }

        private static void TimerTick(object? sender, System.Timers.ElapsedEventArgs e) => SyncGetContent();

        public static async void SyncGetContent()
        {
            string Content = await GetContent();
            ParsingContent(Content);
        }

        public static async Task<string> GetContent()
        {
            Trace.WriteLine(DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy") + " получение контента");
            try
            {
                using (HttpClient client = new HttpClient())
                {
                    string Content = await client.GetStringAsync(Url);
                    Trace.WriteLine(DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy") + " контент получен");
                    return Content;
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine(DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy") + ": ошибка получения контента: " + ex.Message);
                return null;
            }
        }

        public static void ParsingContent(string content)
        {
            try
            {
                Trace.WriteLine(DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy") + " выполнение запроса");

                News.Clear();

                var Html = new HtmlDocument();
                Html.LoadHtml(content);

                var Document = Html.DocumentNode;
                HtmlNodeCollection ContentNews = Document.SelectNodes("//div[contains(@class, 'news__list')]");

                foreach (var ContentNew in ContentNews)
                {
                    string Name = ContentNew.SelectSingleNode(".//div[contains(@class, 'news__title')]/a").InnerText;
                    string Description = ContentNew.SelectSingleNode(".//div[contains(@class, 'news__text')]").InnerText;
                    string Date = ContentNew.SelectSingleNode(".//div[contains(@class, 'news__date')]").InnerHtml;
                    string Src = ContentNew.SelectSingleNode(".//div[contains(@class, 'news__title')]").GetAttributeValue("href", "");

                    if (!string.IsNullOrEmpty(Src) && Src.StartsWith("/"))
                    {
                        Src = "https://prk.perm.ru" + Src;
                    }

                    DateTime DateNew = DateTime.Parse(Date);

                    if (DateNew.Month != Month) continue;

                    News.Add(new Common2.News(
                        Name,
                        Description,
                        DateNew,
                        Src));
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine(DateTime.Now.ToString("HH:mm:ss dd.MM.yyyy") + ": ошибка парсинга контента: " + ex.Message);
            }
        }
    }
}
