using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Serialization.Formatters.Binary;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.ToolTip;

namespace AutoWin;

public class SerializeExt
{
    static SerializeExt()
    {
        AppContext.SetSwitch("System.Runtime.Serialization.EnableUnsafeBinaryFormatterSerialization", true);
    }

#pragma warning disable SYSLIB0011 // Type or member is obsolete
    private static BinaryFormatter CreateBinaryFormatter()
    {
        return new BinaryFormatter();
    }
#pragma warning restore SYSLIB0011 // Type or member is obsolete

    public static void SerializeData(string filename, object data)
    {
        string dirName = new System.IO.FileInfo(filename).DirectoryName;
        if (!System.IO.Directory.Exists(dirName)) { System.IO.Directory.CreateDirectory(dirName); }
#pragma warning disable SYSLIB0011 // Type or member is obsolete
        System.Runtime.Serialization.Formatters.Binary.BinaryFormatter bFormatter = CreateBinaryFormatter();
#pragma warning restore SYSLIB0011 // Type or member is obsolete
        using (System.IO.FileStream outStream = System.IO.File.Create(filename))
        {
#pragma warning disable SYSLIB0011 // Type or member is obsolete
            bFormatter.Serialize(outStream, data);
#pragma warning restore SYSLIB0011 // Type or member is obsolete
        }
    }

    public static byte[] SerializeData(object data)
    {
        byte[] bs;
#pragma warning disable SYSLIB0011 // Type or member is obsolete
        System.Runtime.Serialization.Formatters.Binary.BinaryFormatter bFormatter = CreateBinaryFormatter();
#pragma warning restore SYSLIB0011 // Type or member is obsolete
        using (System.IO.MemoryStream memStream = new())
        {
#pragma warning disable SYSLIB0011 // Type or member is obsolete
            bFormatter.Serialize(memStream, data);
#pragma warning restore SYSLIB0011 // Type or member is obsolete
            bs = memStream.ToArray();
        }
        return bs;
    }

    public static object DeserializeData(string filename)
    {
        object data;
#pragma warning disable SYSLIB0011 // Type or member is obsolete
        System.Runtime.Serialization.Formatters.Binary.BinaryFormatter bFormatter = CreateBinaryFormatter();
#pragma warning restore SYSLIB0011 // Type or member is obsolete
        using (System.IO.FileStream outStream = System.IO.File.OpenRead(filename))
        {
#pragma warning disable SYSLIB0011 // Type or member is obsolete
            data = bFormatter.Deserialize(outStream);
#pragma warning restore SYSLIB0011 // Type or member is obsolete
        }
        return data;
    }

    public static object DeserializeData(byte[] bs)
    {
        object data;
#pragma warning disable SYSLIB0011 // Type or member is obsolete
        System.Runtime.Serialization.Formatters.Binary.BinaryFormatter bFormatter = CreateBinaryFormatter();
#pragma warning restore SYSLIB0011 // Type or member is obsolete
        using (System.IO.MemoryStream memStream = new(bs))
        {
#pragma warning disable SYSLIB0011 // Type or member is obsolete
            data = bFormatter.Deserialize(memStream);
#pragma warning restore SYSLIB0011 // Type or member is obsolete
        }
        return data;
    }

    public static string EncodeDataBase64(object data)
    {
        var bs = SerializeData(data);
        return Convert.ToBase64String(bs);
    }

    public static object DecodeDataBase64(string base64)
    {
        byte[] bs = Convert.FromBase64String(base64);
        return DeserializeData(bs);
    }

    public static T DeepClone<T>(T obj)
    {
        if (obj is null) return default;
        return (T) DeserializeData(SerializeData(obj));
    }


    /// <summary>
    /// Fields from src are deepCloned to tgt
    /// </summary>
    public static void DeepCloneFields(object src, object tgt, Func<string, bool> fieldNameFilter = null, Func<object, bool> srcFieldValueFilter = null, Func<object, bool> tgtFieldValueFilter = null)
    {
        FieldInfo[] srtFieldInfos = src.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        FieldInfo[] tgtFieldInfos = tgt.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        foreach (FieldInfo sInfo in srtFieldInfos)
        {
            if (fieldNameFilter != null && !fieldNameFilter(sInfo.Name)) continue;
            FieldInfo tInfo = tgtFieldInfos.FirstOrDefault(f => f.Name == sInfo.Name);
            if (tInfo != null)
            {
                if (tgtFieldValueFilter != null )
                {
                    object tgtValue = tInfo.GetValue(tgt);
                    if (!tgtFieldValueFilter(tgtValue)) continue;
                }
                object svalue = sInfo.GetValue(src);
                if (srcFieldValueFilter != null && !srcFieldValueFilter(svalue)) continue;
                if (svalue == null || tInfo.FieldType.IsAssignableFrom(svalue.GetType()))
                {
                    tInfo.SetValue(tgt, DeepClone(svalue));
                }
            }
        }
    }

    /// <summary>
    /// Fields from src are copied to tgt without generating a clone
    /// </summary>
    public static void CopyFields(object src, object tgt)
    {
        FieldInfo[] srtFieldInfos = src.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        FieldInfo[] tgtFieldInfos = tgt.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        foreach (FieldInfo sInfo in srtFieldInfos)
        {
            FieldInfo tInfo = tgtFieldInfos.FirstOrDefault(f => f.Name == sInfo.Name);
            if (tInfo != null)
            {
                object svalue = sInfo.GetValue(src);
                if (svalue == null || tInfo.FieldType.IsAssignableFrom(svalue.GetType()))
                {
                    tInfo.SetValue(tgt, svalue);
                }
            }
        }
    }



    public static void gzipSerializeData(string filename, object data)
    {
        using (System.IO.FileStream outStream = System.IO.File.Create(filename))
        {
            using (System.IO.Compression.GZipStream gzip = new(outStream, System.IO.Compression.CompressionMode.Compress))
            {
                gzip.Write(SerializeData(data));
            }
        }
    }
    public static object gzipDeserializeData(string filename)
    {
        byte[] bs;
        using (System.IO.FileStream inStream = System.IO.File.OpenRead(filename))
        {
            using (System.IO.Compression.GZipStream gzip = new(inStream, System.IO.Compression.CompressionMode.Decompress))
            {
                bs = ReadAllBytesFromStream(gzip);
            }
        }
        return DeserializeData(bs);
    }

    public static byte[] ReadAllBytesFromStream(System.IO.Stream stream)
    {
        byte[] bs;
        using (MemoryStream ms = new MemoryStream())
        {
            stream.CopyTo(ms);
            bs = ms.ToArray();
        }
        return bs;
    }
    public static object XmlDeSerialize(string filename, Type dataType)
    {
        var serializer = new System.Xml.Serialization.XmlSerializer(dataType);
        using (var reader = new System.IO.FileStream(filename, System.IO.FileMode.Open))
        {
            return serializer.Deserialize(reader);
        }
    }

    public static object XmlDeSerialize<T>(string filename)
    {
        return (T)XmlDeSerialize(filename, typeof(T));
    }
    public static void XmlSerialize(string filename, object data)
    {
        var serializer = new System.Xml.Serialization.XmlSerializer(data.GetType());
        using (var writer = new System.IO.FileStream(filename, System.IO.FileMode.Create))
        {
            serializer.Serialize(writer, data);
        }
    }

    public static void JsonSerialize(string filename, object data)
    {
        using (var writer = new System.IO.FileStream(filename, System.IO.FileMode.Create))
        {
            JsonSerializer.Serialize(writer, data, new JsonSerializerOptions() { WriteIndented = true, IncludeFields = true });
        }
    }

    public static T JsonDeSerialize<T>(string filename)
    {
        using (var reader = new System.IO.FileStream(filename, System.IO.FileMode.Open))
        {
            return (T) JsonSerializer.Deserialize<T>(reader, new JsonSerializerOptions() { IncludeFields=true});
        }
    }

    public static object JsonDeSerialize(string filename, Type dataType)
    {
        using (var reader = new System.IO.FileStream(filename, System.IO.FileMode.Open))
        {
            return JsonSerializer.Deserialize(reader, dataType);
        }
    }




    public static void CreateZipFromDictionary(Dictionary<string, object> dictionary, string zipFilePath)
    {
        // Create a binary formatter for serialization
#pragma warning disable SYSLIB0011 // Type or member is obsolete
        System.Runtime.Serialization.Formatters.Binary.BinaryFormatter formatter = CreateBinaryFormatter();
#pragma warning restore SYSLIB0011 // Type or member is obsolete
        string dir=Path.GetDirectoryName(zipFilePath);
        if (!Directory.Exists(dir)) { Directory.CreateDirectory(dir); }
        // Create the zip archive and write it to disk
        using (FileStream zipToOpen = new FileStream(zipFilePath, FileMode.Create))
        {
            using (ZipArchive archive = new ZipArchive(zipToOpen, ZipArchiveMode.Create, true))
            {
                foreach (var kvp in dictionary)
                {
                    string entryName = kvp.Key;
                    object obj = kvp.Value;

                    // Serialize the object to a memory stream
                    using (MemoryStream memoryStream = new MemoryStream())
                    {
                        formatter.Serialize(memoryStream, obj);
                        memoryStream.Seek(0, SeekOrigin.Begin);

                        // Create a new entry in the zip archive with the entry name from the dictionary key
                        ZipArchiveEntry entry = archive.CreateEntry(entryName);

                        // Write the serialized object to the zip entry
                        using (Stream entryStream = entry.Open())
                        {
                            memoryStream.CopyTo(entryStream);
                        }
                    }
                }
            }
        }
    }

    public static Dictionary<string, object> ExtractZipToDictionary(string zipFilePath)
    {
        // Create a binary formatter for deserialization
#pragma warning disable SYSLIB0011 // Type or member is obsolete
        System.Runtime.Serialization.Formatters.Binary.BinaryFormatter formatter = CreateBinaryFormatter();
#pragma warning restore SYSLIB0011 // Type or member is obsolete

        // Create a dictionary to hold the extracted objects
        Dictionary<string, object> dictionary = new Dictionary<string, object>();

        // Open the zip archive for reading
        using (FileStream zipToOpen = new FileStream(zipFilePath, FileMode.Open))
        {
            using (ZipArchive archive = new ZipArchive(zipToOpen, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    // Open the zip entry for reading
                    using (Stream entryStream = entry.Open())
                    {
                        // Deserialize the object from the entry stream
                        object obj = formatter.Deserialize(entryStream);

                        // Add the deserialized object to the dictionary with the entry name as the key
                        dictionary[entry.FullName] = obj;
                    }
                }
            }
        }

        return dictionary;
    }

    public void CreateZipFromDirectory(string sourceDirectory, string zipFilePath)
    {
        // Create the zip archive and write it to disk
        using (FileStream zipToOpen = new FileStream(zipFilePath, FileMode.Create))
        {
            using (ZipArchive archive = new ZipArchive(zipToOpen, ZipArchiveMode.Create, true))
            {
                // Add the folder structure and files
                AddFolderToZip(archive, sourceDirectory, string.Empty);
            }
        }
    }

    private void AddFolderToZip(ZipArchive archive, string folderPath, string entryFolderPath)
    {
        // Add all files in the current folder
        foreach (var filePath in Directory.GetFiles(folderPath))
        {
            // Create an entry for each file
            string entryName = Path.Combine(entryFolderPath, Path.GetFileName(filePath));
            archive.CreateEntryFromFile(filePath, entryName);
        }

        // Add all subdirectories
        foreach (var subDirectoryPath in Directory.GetDirectories(folderPath))
        {
            // Create an entry for the subdirectory
            string subDirectoryName = Path.GetFileName(subDirectoryPath);
            string entrySubDirectoryPath = Path.Combine(entryFolderPath, subDirectoryName);
            // Create an empty entry to represent the folder
            archive.CreateEntry(entrySubDirectoryPath + "/");

            // Recursively add subdirectories
            AddFolderToZip(archive, subDirectoryPath, entrySubDirectoryPath);
        }
    }
    public void ExtractZipToDirectory(string zipFilePath, string extractPath)
    {
        // Open the zip archive for reading
        using (FileStream zipToOpen = new FileStream(zipFilePath, FileMode.Open))
        {
            using (ZipArchive archive = new ZipArchive(zipToOpen, ZipArchiveMode.Read))
            {
                // Iterate over each entry in the zip archive
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    // Construct the full path for the entry
                    string fullPath = Path.Combine(extractPath, entry.FullName);

                    // Ensure the directory exists
                    string directoryPath = Path.GetDirectoryName(fullPath);
                    if (!Directory.Exists(directoryPath))
                    {
                        Directory.CreateDirectory(directoryPath);
                    }

                    // If the entry is a file, extract it
                    if (!string.IsNullOrEmpty(entry.Name))
                    {
                        entry.ExtractToFile(fullPath, overwrite: true);
                    }
                }
            }
        }
    }


}
