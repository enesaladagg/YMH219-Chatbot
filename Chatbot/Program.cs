using Chatbot.UI;

namespace Chatbot;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Yakalanmamış hatalar uygulamayı sessizce çökertmesin; kullanıcıya Türkçe bir mesaj gösterilir.
        // Arayüz iş parçacığındaki hatalar ThreadException'a düşer ve uygulama çalışmaya devam eder.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => HataGoster(e.Exception, kapanacak: false);
        // Diğer iş parçacıklarındaki hatalarda .NET süreci yine de sonlandırır; en azından nedeni gösterilir.
        AppDomain.CurrentDomain.UnhandledException += (_, e) => HataGoster(e.ExceptionObject as Exception, e.IsTerminating);

        Application.Run(new MainForm());
    }

    private static void HataGoster(Exception? hata, bool kapanacak)
    {
        var ayrinti = hata?.Message ?? "Bilinmeyen hata.";
        var sonuc = kapanacak
            ? "Uygulama kapanacak."
            : "Uygulama çalışmaya devam edecek; sorun sürerse yeniden başlatın.";
        MessageBox.Show($"Beklenmeyen bir hata oluştu:\n\n{ayrinti}\n\n{sonuc}",
            "Sohbet Asistanı - Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
