using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Xml;
using System.Xml.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

// Setup invokes this before the normal single-instance or controller code.
// Only the current user's visible, interactive GoPanel logon task is in scope.
internal static class Startup
{
    internal const string Name = "GoPanel";
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string Created = "Go Panel Setup / sign-in";
    internal const string Previous = "Go Panel Setup / previous executable: ";
    static readonly XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
    static readonly string[] OlderReleases = {
        "59FC75E86614882F4E998643980B01B6F6A2027EACC9C3C97F0F5B532E35FE0E",
        "08B0758EDAC1EFA278D840810EFCA7458176829A3461DA06941ED04A8294BE17",
        "9EBAF12E936839E9D9A6D8ED19888145EDA69AC23FBB658B5897C562195A2BEA"
    };

    static string App { get { return Application.ExecutablePath; } }
    static bool Equal(string a, string b) { return String.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    static string Bare(string value) { return (value ?? "").Trim().Trim('"'); }

    internal static bool Known(string path)
    {
        if (Equal(path, App)) return true;
        if (String.IsNullOrEmpty(path) || path.Length < 4 || path.Substring(1,2) != @":\" ||
            !Equal(Path.GetFileName(path), "GoPanel.exe") || !File.Exists(path)) return false;
        using (var sha = SHA256.Create())
        using (var f = File.OpenRead(path))
            return OlderReleases.Contains(BitConverter.ToString(sha.ComputeHash(f)).Replace("-", ""));
    }

    static string UserSid { get { using (var u = WindowsIdentity.GetCurrent()) return u.User.Value; } }
    internal static bool CurrentUser(string account)
    {
        if (String.IsNullOrWhiteSpace(account)) return false;
        if (Equal(account, UserSid)) return true;
        if (account.StartsWith("S-", StringComparison.OrdinalIgnoreCase)) return false;
        if (account.Contains("\\") && !Equal(account, Environment.UserDomainName + "\\" + Environment.UserName))
            return false;
        try { return Equal(new NTAccount(account).Translate(typeof(SecurityIdentifier)).Value, UserSid); }
        catch (IdentityNotMappedException) { return false; }
    }

    internal static XElement Parse(string xml)
    {
        using (var reader = XmlReader.Create(new StringReader(xml),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            return XElement.Load(reader);
    }

    internal static XElement NewTask(string path, string sid)
    {
        var task = Parse(@"<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Author>Nachoguy</Author>
    <Description>Open Go Panel when this user signs in to Windows.</Description>
    <Documentation />
  </RegistrationInfo>
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId /></LogonTrigger></Triggers>
  <Principals><Principal id=""User"">
    <UserId /><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel>
  </Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <Enabled>true</Enabled><Hidden>false</Hidden><ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
  </Settings>
  <Actions Context=""User""><Exec><Command /></Exec></Actions>
</Task>");
        foreach (var user in task.Descendants(ns + "UserId")) user.Value = sid;
        task.Descendants(ns + "Documentation").Single().Value = Created;
        task.Descendants(ns + "Command").Single().Value = path;
        return task;
    }

    static XElement SingleChild(XElement parent, string name)
    {
        if (parent == null || parent.Elements().Count() != 1) return null;
        return parent.Element(ns + name);
    }

    static bool Enabled(XElement element)
    {
        var setting = (string)element.Element(ns + "Enabled");
        return setting == null || setting == "true" || setting == "1";
    }

    // Never replace an unrelated task, another user's task, or an elevated task.
    internal static string Target(XElement task, Func<string,bool> own)
    {
        if (task == null || task.Name != ns + "Task") return null;
        var action = SingleChild(task.Element(ns + "Actions"), "Exec");
        var principal = SingleChild(task.Element(ns + "Principals"), "Principal");
        var trigger = SingleChild(task.Element(ns + "Triggers"), "LogonTrigger");
        if (action == null || principal == null || trigger == null ||
            !own((string)principal.Element(ns + "UserId")) || !own((string)trigger.Element(ns + "UserId")) ||
            (string)principal.Element(ns + "LogonType") != "InteractiveToken" ||
            ((string)principal.Element(ns + "RunLevel") ?? "LeastPrivilege") != "LeastPrivilege" ||
            !String.IsNullOrWhiteSpace((string)action.Element(ns + "Arguments"))) return null;
        string path = Bare((string)action.Element(ns + "Command"));
        if (path.Length < 4 || path.Substring(1,2) != @":\" || !Equal(Path.GetFileName(path), "GoPanel.exe")) return null;
        return path;
    }

    internal enum Change { Keep, Add, Update, Delete, Conflict }
    internal static Change Plan(bool remove, XElement task, string path, string sid,
                                Func<string,bool> own, Func<string,bool> known, out XElement next)
    {
        next = null;
        if (task == null)
        {
            if (remove) return Change.Keep;
            next = NewTask(path, sid);
            return Change.Add;
        }
        string current = Target(task, own);
        if (current == null) return remove ? Change.Keep : Change.Conflict;
        var reg = task.Element(ns + "RegistrationInfo");
        if (reg == null) return remove ? Change.Keep : Change.Conflict;
        var note = (string)reg.Element(ns + "Documentation");
        if (remove)
        {
            if (!Equal(current, path)) return Change.Keep;
            if (note == Created) return Change.Delete;
            if (note == null || !note.StartsWith(Previous, StringComparison.Ordinal)) return Change.Keep;
            string old = note.Substring(Previous.Length);
            if (Equal(old, path) || !known(old)) return Change.Delete;
            next = new XElement(task);
            next.Element(ns + "RegistrationInfo").Element(ns + "Documentation").Remove();
            next.Descendants(ns + "Command").Single().Value = old;
            return Change.Update;
        }
        var settings = task.Element(ns + "Settings");
        if ((settings != null && !Enabled(settings)) || !Enabled(task.Descendants(ns + "LogonTrigger").Single()))
            return Change.Conflict;
        if (Equal(current, path)) return Change.Keep;
        if (note != null || !known(current)) return Change.Conflict;
        // Preserve the user's original logon trigger, power settings and other options.
        next = new XElement(task);
        next.Element(ns + "RegistrationInfo").Add(new XElement(ns + "Documentation", Previous + current));
        next.Descendants(ns + "Command").Single().Value = path;
        return Change.Update;
    }

    static dynamic Root()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
        service.Connect();
        return service.GetFolder(@"\");
    }

    static string ReadTask(object folder)
    {
        dynamic root = folder;
        try { return (string)root.GetTask(Name).Xml; }
        catch (Exception e)
        {
            if (e.HResult == unchecked((int)0x80070002)) return null;
            throw;
        }
    }

    internal static string ScheduledPath()
    {
        try
        {
            string xml = ReadTask((object)Root());
            return xml == null ? null : Target(Parse(xml), CurrentUser);
        }
        catch { return null; }
    }

    internal static string RunEntry()
    {
        return Bare(Registry.GetValue(@"HKEY_CURRENT_USER\" + Run, Name, null) as string);
    }

    internal static void SetRun(bool enable)
    {
        string old = RunEntry();
        if (old.Length != 0 && !Known(old))
            throw new InvalidOperationException("A different startup entry already uses the GoPanel name.");
        if (enable && ScheduledPath() != null)
            throw new InvalidOperationException("Go Panel already has a scheduled task.");
        using (var key = Registry.CurrentUser.CreateSubKey(Run))
        {
            if (enable) key.SetValue(Name, "\"" + App + "\"");
            else key.DeleteValue(Name, false);
        }
    }

    // 0 success, 2 conflicting task, 3 scheduler failure, 4 duplicate Run entry.
    internal static int Configure(bool remove)
    {
        try
        {
            dynamic root = Root();
            string before = ReadTask((object)root);
            XElement task = before == null ? null : Parse(before), next;
            string sid = UserSid;
            Change change = Plan(remove, task, App, sid, CurrentUser, Known, out next);
            if (change == Change.Conflict) return 2;
            if (change != Change.Keep)
            {
                if (ReadTask((object)root) != before) return 2;
                if (change == Change.Delete) root.DeleteTask(Name, 0);
                else
                {
                    // TASK_CREATE or TASK_UPDATE, never a blind overwrite.
                    // TASK_LOGON_INTERACTIVE_TOKEN uses the signed-in user's session.
                    root.RegisterTask(Name, next.ToString(SaveOptions.DisableFormatting),
                        change == Change.Add ? 2 : 4, sid, null, 3);
                }
            }
            if (remove) return 0;
            if (!Equal(ScheduledPath(), App)) return 3;
            try
            {
                string legacy = RunEntry();
                if (legacy.Length > 0 && Known(legacy)) SetRun(false);
            }
            catch { return 4; }
            return 0;
        }
        catch { return 3; }
    }
}
