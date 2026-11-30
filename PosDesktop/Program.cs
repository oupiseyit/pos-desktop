using PosDesktop.Core.Data;

namespace PosDesktop;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        PosDb db;
        try
        {
            db = PosDb.Open();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open the database at {PosDb.DefaultPath}\n\n{ex.Message}", "POS", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        using (db) Application.Run(new MainForm(db));
    }
}
