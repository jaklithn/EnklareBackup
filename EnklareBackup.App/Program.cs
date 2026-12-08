using EnklareBackup.App;
using Photino.NET;

var window = new PhotinoWindow()
    .SetTitle("Enklare Backup")
    .SetSize(new System.Drawing.Size(900, 760))
    .Center()
    .SetResizable(true);

var controller = new AppController(window);
window.RegisterWebMessageReceivedHandler((_, message) => controller.Handle(message));
window.Load(Path.Combine(AppContext.BaseDirectory, "wwwroot", "index.html"));
MacDockIcon.TrySet(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png"));
window.WaitForClose();
