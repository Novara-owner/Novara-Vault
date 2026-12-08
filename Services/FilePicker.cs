using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Novara.Services;






internal static class FilePicker
{
    private const uint FOS_PICKFOLDERS = 0x20;
    private const uint FOS_FORCEFILESYSTEM = 0x40;
    private const uint FOS_OVERWRITEPROMPT = 0x2;
    private const uint FOS_ALLOWMULTISELECT = 0x200;
    private const uint SIGDN_FILESYSPATH = 0x80058000;
    private const int HR_CANCELLED = unchecked((int)0x800704C7);
    private static readonly Guid IID_IShellItem = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");


    public static string? PickFile(string? filters = null, string? title = null)
    {
        var paths = Core(folders: false, multi: false, filters: filters, title: title);
        return paths.Count > 0 ? paths[0] : null;
    }


    public static List<string> PickFiles(string filters, string? title = null)
        => Core(folders: false, multi: true, filters: filters, title: title);


    public static string? PickFolder(string? title = null, bool startAtDesktop = false)
    {
        var paths = Core(folders: true, multi: false, filters: null, title: title, startAtDesktop: startAtDesktop);
        return paths.Count > 0 ? paths[0] : null;
    }


    public static string? PickSaveFile(string defaultName, (string Name, string[] Extensions)[] choices, string? title = null)
    {
        var dlg = (IFileSaveDialog)new FileSaveDialogRCW();
        try
        {
            dlg.GetOptions(out var fos);
            fos |= FOS_FORCEFILESYSTEM | FOS_OVERWRITEPROMPT;
            dlg.SetOptions(fos);
            if (choices is { Length: > 0 })
            {
                dlg.SetFileTypes((uint)choices.Length, choices.Select(c => new FilterSpec { Name = c.Name, Spec = string.Join(";", c.Extensions) }).ToArray());
                dlg.SetFileTypeIndex(1);
            }
            if (!string.IsNullOrWhiteSpace(defaultName)) dlg.SetFileName(defaultName);



            if (choices is { Length: > 0 } && choices[0].Extensions.Length > 0)
                dlg.SetDefaultExtension(choices[0].Extensions[0].TrimStart('.'));
            var hwnd = App.MainWindow is null ? nint.Zero : WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            var hr = dlg.Show(hwnd);
            if (hr == HR_CANCELLED) return null;
            if (hr != 0) Marshal.ThrowExceptionForHR(hr);


            IShellItem? item = null;
            string? path;
            try
            {
                dlg.GetResult(out item);
                path = ItemPath(item);



                if (path != null && choices is { Length: > 0 }
                    && string.IsNullOrEmpty(System.IO.Path.GetExtension(path)))
                {
                    var selected = choices[0];
                    if (dlg.GetFileTypeIndex(out var typeIndex) == 0 && typeIndex >= 1 && typeIndex <= choices.Length)
                        selected = choices[(int)typeIndex - 1];
                    if (selected.Extensions.Length > 0) path += selected.Extensions[0];
                }
            }
            finally
            {
                ReleaseCom(item);
            }
            return path;
        }
        finally
        {

            Marshal.FinalReleaseComObject(dlg);
        }
    }

    private static List<string> Core(bool folders, bool multi, string? filters, string? title, bool startAtDesktop = false)
    {
        var dlg = (IFileOpenDialog)new FileOpenDialogRCW();
        try
        {
            return CoreWith(dlg, folders, multi, filters, title, startAtDesktop);
        }
        finally
        {

            Marshal.FinalReleaseComObject(dlg);
        }
    }

    private static List<string> CoreWith(
        IFileOpenDialog dlg, bool folders, bool multi, string? filters, string? title, bool startAtDesktop)
    {
        var result = new List<string>();
        dlg.GetOptions(out var fos);
        fos |= FOS_FORCEFILESYSTEM;
        if (folders) fos |= FOS_PICKFOLDERS;
        if (multi) fos |= FOS_ALLOWMULTISELECT;
        dlg.SetOptions(fos);
        if (!string.IsNullOrWhiteSpace(title)) dlg.SetTitle(title);
        if (!folders)
        {
            var spec = string.IsNullOrWhiteSpace(filters) ? "*.*" : filters;
            dlg.SetFileTypes(1, new[] { new FilterSpec { Name = spec, Spec = spec } });
            dlg.SetFileTypeIndex(1);
        }


        if (startAtDesktop)
        {
            IShellItem? startFolder = null;
            try
            {
                if (SHCreateItemFromParsingName("shell:Desktop", 0, IID_IShellItem, out startFolder) == 0)
                    dlg.SetFolder(startFolder);
            }
            finally { ReleaseCom(startFolder); }
        }

        var hwnd = App.MainWindow is null ? nint.Zero : WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
        var hr = dlg.Show(hwnd);
        if (hr == HR_CANCELLED) return result;
        if (hr != 0) Marshal.ThrowExceptionForHR(hr);

        if (!multi)
        {
            IShellItem? item = null;
            try
            {
                dlg.GetResult(out item);
                var path = ItemPath(item);
                if (path != null) result.Add(path);
            }
            finally { ReleaseCom(item); }
            return result;
        }
        IShellItemArray? items = null;
        try
        {
            var hrResults = dlg.GetResults(out items);
            if (hrResults != 0) Marshal.ThrowExceptionForHR(hrResults);
            items.GetCount(out var count);
            for (uint i = 0; i < count; i++)
            {
                IShellItem? one = null;
                try
                {
                    if (items.GetItemAt(i, out one) != 0) continue;
                    var path = ItemPath(one);
                    if (path != null) result.Add(path);
                }
                finally { ReleaseCom(one); }
            }
        }
        finally { ReleaseCom(items); }
        return result;
    }

    private static string? ItemPath(IShellItem? item)
    {
        if (item is null) return null;
        if (item.GetDisplayName(SIGDN_FILESYSPATH, out var p) != 0) return null;
        try { return Marshal.PtrToStringUni(p); }
        finally { Marshal.FreeCoTaskMem(p); }
    }


    private static void ReleaseCom(object? comObject)
    {
        if (comObject is null) return;
        try { if (Marshal.IsComObject(comObject)) Marshal.FinalReleaseComObject(comObject); } catch { }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FilterSpec
    {
        public string Name;
        public string Spec;
    }

    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
    private class FileOpenDialogRCW { }

    [ComImport, Guid("C0B4E2F3-BA21-4773-8DBA-335EC946EB8B")]
    private class FileSaveDialogRCW { }

    [ComImport, Guid("84BCCD23-5FDE-4CDB-AEA4-AF64B83D78AB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileSaveDialog
    {
        [PreserveSig] int Show(nint hwndOwner);

        void SetFileTypes(uint cFileTypes, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] FilterSpec[] rgFilterSpec);
        void SetFileTypeIndex(uint iFileType);
        [PreserveSig] int GetFileTypeIndex(out uint piFileType);
        void Advise(nint pfde, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOptions(uint fos);
        void GetOptions(out uint pfos);
        void SetDefaultFolder(IShellItem psi);
        void SetFolder(IShellItem psi);
        [PreserveSig] int GetFolder(out IShellItem ppsi);
        [PreserveSig] int GetCurrentSelection(out IShellItem ppsi);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        [PreserveSig] int GetFileName(out nint ppszName);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        void GetResult(out IShellItem ppsi);
        void AddPlace(IShellItem psi, int fdap);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
        void Close(int hr);
        [PreserveSig] int SetClientGuid(ref Guid guid);
        [PreserveSig] int ClearClientData();
        [PreserveSig] int SetFilter(nint pFilter);
        void SetSaveAsItem(IShellItem psi);
        [PreserveSig] int GetProperties(out nint ppStore);
        [PreserveSig] int SetProperties(nint pStore);
        [PreserveSig] int ApplyProperties(IShellItem psi, nint pStore, nint hwnd, nint pSink);
    }

    [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        [PreserveSig] int Show(nint hwndOwner);

        void SetFileTypes(uint cFileTypes, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] FilterSpec[] rgFilterSpec);
        void SetFileTypeIndex(uint iFileType);
        [PreserveSig] int GetFileTypeIndex(out uint piFileType);
        void Advise(nint pfde, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOptions(uint fos);
        void GetOptions(out uint pfos);
        void SetDefaultFolder(IShellItem psi);
        void SetFolder(IShellItem psi);
        [PreserveSig] int GetFolder(out IShellItem ppsi);
        [PreserveSig] int GetCurrentSelection(out IShellItem ppsi);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        [PreserveSig] int GetFileName(out nint ppszName);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        void GetResult(out IShellItem ppsi);
        void AddPlace(IShellItem psi, int fdap);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
        void Close(int hr);
        [PreserveSig] int SetClientGuid(ref Guid guid);
        [PreserveSig] int ClearClientData();
        [PreserveSig] int SetFilter(nint pFilter);

        [PreserveSig] int GetResults(out IShellItemArray ppenumShellItems);
        [PreserveSig] int GetSelectedItems(out nint ppsai);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        [PreserveSig] int BindToHandler(nint pbc, ref Guid bhid, ref Guid riid, out nint ppv);
        [PreserveSig] int GetParent(out IShellItem ppsi);
        [PreserveSig] int GetDisplayName(uint sigdnName, out nint ppszName);
        [PreserveSig] int GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        [PreserveSig] int Compare(IShellItem psi, uint hint, out int piOrder);
    }



    [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemArray
    {
        [PreserveSig] int BindToHandler(nint pbc, ref Guid bhid, ref Guid riid, out nint ppvOut);
        [PreserveSig] int GetPropertyStore(uint flags, ref Guid riid, out nint ppv);
        [PreserveSig] int GetPropertyDescriptionList(nint keyType, ref Guid riid, out nint ppv);
        [PreserveSig] int GetAttributes(uint attribFlags, uint sfgaoMask, out uint psfgaoAttribs);
        [PreserveSig] int GetCount(out uint pdwNumItems);
        [PreserveSig] int GetItemAt(uint dwIndex, out IShellItem ppsi);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string pszPath, nint pbc, in Guid riid, out IShellItem ppv);
}
