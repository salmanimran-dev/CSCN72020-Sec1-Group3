using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using HCRMS;
using HCRMS.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ControllerTests;

[TestClass]
[DoNotParallelize]
public class FinalUIIntegrationTests
{
    private static void RunUI(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { failure = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static void Invoke(Control c, string method, EventArgs e) =>
        c.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(c, new object[] { e });
    private static void Key(Control c, Keys key) => Invoke(c, "OnKeyDown", new KeyEventArgs(key));
    private static void Mouse(Control c, string method, int x, int y, int delta = 0) =>
        Invoke(c, method, new MouseEventArgs(MouseButtons.Left, 1, x, y, delta));
    private static void Render(Control c)
    {
        c.CreateControl(); c.PerformLayout();
        using var bitmap = new Bitmap(c.Width, c.Height);
        c.DrawToBitmap(bitmap, c.ClientRectangle);
    }
    private static IEnumerable<Control> Children(Control c)
    {
        foreach (Control child in c.Controls)
        {
            yield return child;
            foreach (var nested in Children(child)) yield return nested;
        }
    }

    [TestMethod]
    public void StepperBoundsAndSilentUpdates() => RunUI(() =>
    {
        using var c = new NumberStepper { Minimum = 10, Maximum = 30, Step = 0.5 };
        int changes = 0; c.ValueChanged += (_, _) => changes++;
        c.Value = 20.2; Assert.AreEqual(20.0, c.Value, 0.001);
        c.Value = 20; Assert.AreEqual(1, changes);
        c.Value = 100; Assert.AreEqual(30.0, c.Value, 0.001);
        c.Value = -100; Assert.AreEqual(10.0, c.Value, 0.001);
        c.SetSilently(22.25); Assert.AreEqual(22.25, c.Value, 0.001);
        Assert.AreEqual(3, changes);
    });

    [TestMethod]
    public void StepperMouseAndKeyboard() => RunUI(() =>
    {
        using var c = new NumberStepper { Size = new Size(240, 48) };
        c.Value = 20;
        Mouse(c, "OnMouseMove", 2, 20); Render(c);
        Mouse(c, "OnMouseDown", 2, 20); Assert.AreEqual(19.0, c.Value, 0.001);
        Mouse(c, "OnMouseMove", 238, 20); Render(c);
        Mouse(c, "OnMouseDown", 238, 20); Assert.AreEqual(20.0, c.Value, 0.001);
        Mouse(c, "OnMouseDown", 120, 20); Assert.AreEqual(20.0, c.Value, 0.001);
        Key(c, Keys.Up); Key(c, Keys.Add); Key(c, Keys.Oemplus);
        Assert.AreEqual(23.0, c.Value, 0.001);
        Key(c, Keys.Down); Key(c, Keys.Subtract); Key(c, Keys.OemMinus);
        Assert.AreEqual(20.0, c.Value, 0.001);
        Invoke(c, "OnMouseLeave", EventArgs.Empty);
        c.Enabled = false; Key(c, Keys.Up); Mouse(c, "OnMouseDown", 238, 20);
        Assert.AreEqual(20.0, c.Value, 0.001); Render(c);
    });

    [TestMethod]
    public void SliderKeyboardAndBounds() => RunUI(() =>
    {
        using var c = new RangeSlider { Minimum = 10, Maximum = 30, Step = 2 };
        int changes = 0; c.ValueChanged += (_, _) => changes++;
        c.SetSilently(20); Assert.AreEqual(0, changes);
        Key(c, Keys.Home); Assert.AreEqual(10.0, c.Value, 0.001); Render(c);
        Key(c, Keys.End); Assert.AreEqual(30.0, c.Value, 0.001);
        Key(c, Keys.Left); Key(c, Keys.Down); Assert.AreEqual(26.0, c.Value, 0.001);
        Key(c, Keys.Right); Key(c, Keys.Up); Assert.AreEqual(30.0, c.Value, 0.001);
        c.Value = 100; Assert.AreEqual(6, changes);
        c.Enabled = false; Key(c, Keys.Home); Assert.AreEqual(30.0, c.Value, 0.001); Render(c);
    });

    [TestMethod]
    public void SliderDragStopsAfterRelease() => RunUI(() =>
    {
        using var c = new RangeSlider { Size = new Size(300, 30) };
        Mouse(c, "OnMouseDown", 0, 15); Assert.AreEqual(0.0, c.Value, 0.001);
        Mouse(c, "OnMouseMove", 150, 15); Assert.AreEqual(50.0, c.Value, 0.001); Render(c);
        Mouse(c, "OnMouseMove", 299, 15); Assert.AreEqual(100.0, c.Value, 0.001);
        Mouse(c, "OnMouseUp", 299, 15); Mouse(c, "OnMouseMove", 0, 15);
        Assert.AreEqual(100.0, c.Value, 0.001);
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SelectBoxSelectionAndRendering(bool inline) => RunUI(() =>
    {
        using var c = new SelectBox(inline);
        int changes = 0; c.SelectedIndexChanged += (_, _) => changes++;
        c.SetItems(Array.Empty<string>()); Assert.AreEqual(-1, c.SelectedIndex);
        Key(c, Keys.Enter); c.FitToItems(180); Render(c);
        c.SetItems(new[] { "ICU", "NICU", "Operating room" });
        Assert.AreEqual("ICU", c.SelectedText);
        Key(c, Keys.Down); Assert.AreEqual("NICU", c.SelectedText);
        c.SelectedIndex = 99; Assert.AreEqual("Operating room", c.SelectedText);
        c.SelectedIndex = 99; Assert.AreEqual(3, changes);
        Key(c, Keys.Up); Assert.AreEqual(1, c.SelectedIndex);
        c.SelectedIndex = -10; Assert.AreEqual(0, c.SelectedIndex);
        c.FitToItems(200); Assert.IsTrue(c.Width >= 200);
        Invoke(c, "OnMouseEnter", EventArgs.Empty); Render(c);
        Invoke(c, "OnMouseLeave", EventArgs.Empty);
        c.Enabled = false; Key(c, Keys.Space); Render(c);
    });

    private static HCRMS.DataTable MakeTable()
    {
        var c = new HCRMS.DataTable { Size = new Size(800, 300), Expandable = true, UppercaseHeader = true };
        c.SetColumns(new TableColumn("Description", 4), new TableColumn("Status", 2, ColumnKind.Pill),
            new TableColumn("Action", 2, ColumnKind.Link), new TableColumn("More", 1, ColumnKind.Chevron));
        return c;
    }
    private static TableRow Row(int id) => new TableRow(
        new TableCell("Temperature critical") { Highlight = "critical", HighlightColour = Color.Red },
        new TableCell("Critical", Color.Red), new TableCell("Review"), new TableCell(""))
        { Key = id, Detail = "Full description for the selected clinical alert." };

    [TestMethod]
    public void TableSelectionSurvivesRefresh() => RunUI(() =>
    {
        using var c = MakeTable();
        c.SetRows(new List<TableRow>()); Render(c); c.SelectIndex(10); Assert.IsNull(c.SelectedRow);
        c.SetRows(new List<TableRow> { Row(1), Row(2), Row(3) });
        int changes = 0; c.SelectionChanged += (_, _) => changes++;
        c.SelectIndex(99); Assert.AreEqual(3, c.SelectedRow!.Key);
        c.SelectIndex(99); Assert.AreEqual(1, changes);
        c.SetRows(new List<TableRow> { Row(3), Row(1) }); Assert.AreEqual(3, c.SelectedRow!.Key);
        c.ClearSelection(); c.ClearSelection(); Assert.AreEqual(2, changes);
        c.SelectIndex(-10); Assert.AreEqual(3, c.SelectedRow!.Key);
        c.SetRows(new List<TableRow> { Row(1) }); Assert.IsNull(c.SelectedRow);
    });

    [TestMethod]
    public void TableKeyboardExpansionAndActivation() => RunUI(() =>
    {
        using var c = MakeTable(); c.SetRows(new List<TableRow> { Row(1), Row(2) });
        TableRow? activated = null; c.RowActivated += (_, row) => activated = row;
        Key(c, Keys.Enter); Assert.IsNull(activated);
        Key(c, Keys.Down); Assert.AreEqual(1, c.SelectedRow!.Key);
        Key(c, Keys.Down); Assert.AreEqual(2, c.SelectedRow!.Key);
        Key(c, Keys.Up); Assert.AreEqual(1, c.SelectedRow!.Key);
        Key(c, Keys.Space); Render(c);
        Key(c, Keys.Enter); Assert.AreEqual(1, activated!.Key);
        Invoke(c, "OnDoubleClick", EventArgs.Empty); Render(c);
        c.Expandable = false; Key(c, Keys.Space); c.HeaderBackground = false; Render(c);
    });

    [TestMethod]
    public void TableMouseLinksAndScrolling() => RunUI(() =>
    {
        using var c = MakeTable();
        c.SetRows(Enumerable.Range(1, 30).Select(Row).ToList());
        Assert.AreEqual(30, c.RowCount);
        int links = 0; c.LinkClicked += (_, e) => { Assert.AreEqual(2, e.Column); links++; };
        Mouse(c, "OnMouseDown", 600, 5); Assert.IsNull(c.SelectedRow);
        int y = Theme.Scale(c, 36) + Theme.Scale(c, 10);
        Mouse(c, "OnMouseMove", 600, y); Render(c);
        Mouse(c, "OnMouseDown", 600, y); Assert.AreEqual(1, links);
        Mouse(c, "OnMouseDown", 740, y); Render(c);
        Mouse(c, "OnMouseWheel", 100, y, -120); Render(c);
        c.SelectIndex(29); Assert.AreEqual(30, c.SelectedRow!.Key); Render(c);
        c.SelectIndex(0); Invoke(c, "OnMouseLeave", EventArgs.Empty); Render(c);
        c.SetRows(new List<TableRow>()); Render(c);
    });

    [TestMethod]
    public void HeaderMenuRaisesSessionActions() => RunUI(() =>
    {
        using var c = new HeaderBar { Width = 1000 };
        int settings = 0, locks = 0, signouts = 0;
        c.AccountSettingsClicked += (_, _) => settings++;
        c.LockClicked += (_, _) => locks++;
        c.SignOutClicked += (_, _) => signouts++;
        foreach (var role in new[] { StaffRole.Nurse, StaffRole.HealthcareAssistant, StaffRole.Administrator })
        { c.ShowSession(new UserSession(role)); Render(c); }
        var menu = (ContextMenuStrip)typeof(HeaderBar).GetField("menu", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(c)!;
        foreach (var item in menu.Items.OfType<ToolStripMenuItem>()) item.PerformClick();
        Assert.AreEqual(1, settings); Assert.AreEqual(1, locks); Assert.AreEqual(1, signouts);
        c.ShowSession(null); Render(c); menu.Dispose();
    });

    [TestMethod]
    public void SidebarNavigationAndSignOut() => RunUI(() =>
    {
        using var c = new Sidebar { Size = new Size(236, 900) };
        string? selected = null; int signouts = 0;
        c.PageSelected += (_, key) => selected = key;
        c.SignOutClicked += (_, _) => signouts++;
        foreach (var item in Children(c).OfType<NavItem>())
        {
            Key(item, Keys.Enter); Assert.AreEqual(item.Key, selected);
            c.Select(item.Key); Assert.IsTrue(item.Selected);
        }
        c.ShowSession(new UserSession(StaffRole.Nurse)); Render(c);
        Invoke(Children(c).OfType<FlatButton>().First(b => b.Text.Contains("Sign out")), "OnClick", EventArgs.Empty);
        Assert.AreEqual(1, signouts); c.ShowSession(null); Render(c);
    });

    [TestMethod]
    public void LoginRoleKeyboardNavigation() => RunUI(() =>
    {
        using var c = new SignInPage { Size = new Size(1400, 900) };
        var tiles = Children(c).OfType<RoleTile>().ToList();
        Assert.AreEqual(3, tiles.Count);
        var nurse = tiles.Single(t => t.Role == StaffRole.Nurse);
        var admin = tiles.Single(t => t.Role == StaffRole.Administrator);
        Invoke(nurse, "OnClick", EventArgs.Empty); Assert.IsTrue(nurse.Selected);
        Key(nurse, Keys.Right); Assert.IsFalse(nurse.Selected);
        Key(admin, Keys.Enter); Assert.IsTrue(admin.Selected);
        Assert.AreEqual(1, tiles.Count(t => t.Selected));
        var input = Children(c).OfType<TextBox>().Single();
        Assert.IsTrue(input.UseSystemPasswordChar); Assert.AreEqual(6, input.MaxLength);
        c.Reset(StaffRole.Nurse); Assert.IsTrue(nurse.Selected); Render(c);
    });

    [TestMethod]
    public void ConfirmationWithoutOwnerReturnsFalse() => RunUI(() =>
    {
        Assert.IsFalse(ConfirmDialog.Ask(null, "Confirm", "Message", "Note", "OK"));
    });
}
