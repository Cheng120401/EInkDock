using System;
using System.IO;
using System.Security.Cryptography;

namespace InkAssistant {
public static class BackgroundPreservation {
    static string Digest(string file) {
        using(var stream=File.OpenRead(file))using(var hash=SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
    }
    static string ResolveBackupRoot(string targetPath) {
        string dir=targetPath;
        if(!String.IsNullOrEmpty(dir)) {
            dir=Path.GetFullPath(dir);
            if(dir.EndsWith(".theme",StringComparison.OrdinalIgnoreCase) || File.Exists(dir))
                dir=Path.GetDirectoryName(dir);
        }
        // Never write backups inside Windows system directories; fall back to user local app data.
        string winDir=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if(String.IsNullOrEmpty(dir) || (!String.IsNullOrEmpty(winDir) && dir.StartsWith(winDir,StringComparison.OrdinalIgnoreCase))) {
            dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EInkDock");
        }
        return Path.Combine(dir,"wallpaper-backups");
    }
    public static void Protect(Snapshot snapshot,string stateDirOrThemeFile) {
        // A solid color has no image. Never substitute a default wallpaper.
        if(String.IsNullOrEmpty(snapshot.Wallpaper))return;
        if(!File.Exists(snapshot.Wallpaper))throw new InvalidOperationException("原壁纸文件不可读，未切换主题；请先确认桌面背景。");
        string directory=ResolveBackupRoot(stateDirOrThemeFile);
        Directory.CreateDirectory(directory);
        string hash=Digest(snapshot.Wallpaper),extension=Path.GetExtension(snapshot.Wallpaper);
        if(String.IsNullOrEmpty(extension))extension=".jpg"; // Windows' TranscodedWallpaper cache is JPEG.
        string backup=Path.Combine(directory,hash+extension);
        if(!File.Exists(backup))File.Copy(snapshot.Wallpaper,backup,false);
        if(Digest(backup)!=hash || Digest(snapshot.Wallpaper)!=hash)
            throw new InvalidOperationException("壁纸备份未通过内容核对，未切换主题。");
        snapshot.WallpaperBackup=backup;
    }
    static string cachedBackupPath,cachedBackupDigest;
    static long cachedBackupLength;
    static DateTime cachedBackupWriteUtc;
    static string DigestBackup(string file) {
        var fi=new FileInfo(file);
        if(String.Equals(cachedBackupPath,file,StringComparison.OrdinalIgnoreCase) && cachedBackupLength==fi.Length && cachedBackupWriteUtc==fi.LastWriteTimeUtc && !String.IsNullOrEmpty(cachedBackupDigest))
            return cachedBackupDigest;
        string d=Digest(file);
        cachedBackupPath=file;cachedBackupLength=fi.Length;cachedBackupWriteUtc=fi.LastWriteTimeUtc;cachedBackupDigest=d;
        return d;
    }
    public static bool WallpaperMatches(Snapshot snapshot,string actual) {
        if(!String.IsNullOrEmpty(snapshot.WallpaperBackup)) {
            if(!File.Exists(snapshot.WallpaperBackup) || String.IsNullOrEmpty(actual) || !File.Exists(actual))return false;
            return DigestBackup(snapshot.WallpaperBackup)==Digest(actual);
        }
        return String.Equals(snapshot.Wallpaper??"",actual??"",StringComparison.OrdinalIgnoreCase);
    }
    public static void RestoreWallpaper(Snapshot snapshot) {
        if(WallpaperMatches(snapshot,Native.Wallpaper()))return;
        string file=String.IsNullOrEmpty(snapshot.WallpaperBackup)?snapshot.Wallpaper:snapshot.WallpaperBackup;
        if(!String.IsNullOrEmpty(file) && !File.Exists(file))throw new InvalidOperationException("原壁纸备份不可读，恢复点已保留。");
        Native.Wallpaper(file??"");
    }
}
}
