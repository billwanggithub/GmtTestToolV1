using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

// 簡化的 Model 類來表示數據結構
public class BitModel
{
    public string Name { get; set; }
    public string Tag { get; set; }
    public int Index { get; set; }
    public string Description { get; set; }
}

public class VariableModel
{
    public string Name { get; set; }
    public string Tag { get; set; }
    public int Index { get; set; }
    public uint Mask { get; set; }
    public string Description { get; set; }
}

public class RegisterModel
{
    public uint Address { get; set; }
    public string Name { get; set; }
    public uint PorValue { get; set; }
    public bool IsBackDoor { get; set; }
    public System.Collections.Generic.List<object> Fields { get; set; } = new();
}

public class RegisterCollectionModel
{
    public System.Collections.Generic.List<RegisterModel> General { get; set; } = new();
    public System.Collections.Generic.List<RegisterModel> BackDoor { get; set; } = new();
}

class ConvertToXml
{
    static int CalculateBitWidth(uint mask)
    {
        int width = 0;
        while (mask > 0)
        {
            width++;
            mask >>= 1;
        }
        return width;
    }

    static void WriteField(XmlWriter writer, object field)
    {
        if (field is BitModel bitField)
        {
            writer.WriteStartElement("field");
            writer.WriteElementString("name", bitField.Name);
            if (!string.IsNullOrEmpty(bitField.Tag))
                writer.WriteElementString("tag", bitField.Tag);
            if (!string.IsNullOrEmpty(bitField.Description))
                writer.WriteElementString("description", bitField.Description);
            writer.WriteElementString("bitOffset", bitField.Index.ToString());
            writer.WriteElementString("bitWidth", "1");
            writer.WriteEndElement();
        }
        else if (field is VariableModel varField)
        {
            writer.WriteStartElement("field");
            writer.WriteElementString("name", varField.Name);
            if (!string.IsNullOrEmpty(varField.Tag))
                writer.WriteElementString("tag", varField.Tag);
            if (!string.IsNullOrEmpty(varField.Description))
                writer.WriteElementString("description", varField.Description);
            writer.WriteElementString("bitOffset", varField.Index.ToString());
            writer.WriteElementString("bitWidth", CalculateBitWidth(varField.Mask).ToString());
            writer.WriteEndElement();
        }
    }

    static void WriteRegister(XmlWriter writer, RegisterModel reg)
    {
        writer.WriteStartElement("register");
        writer.WriteElementString("name", reg.Name);
        writer.WriteElementString("tag", reg.Name);
        writer.WriteElementString("displayName", reg.Name);
        writer.WriteElementString("description", reg.Name);
        writer.WriteElementString("addressOffset", $"0x{reg.Address:X}");
        writer.WriteElementString("size", "0x08");
        writer.WriteElementString("access", "read-write");
        writer.WriteElementString("resetValue", $"0x{reg.PorValue:X8}");

        if (reg.Fields != null && reg.Fields.Count > 0)
        {
            writer.WriteStartElement("fields");
            foreach (var field in reg.Fields)
            {
                WriteField(writer, field);
            }
            writer.WriteEndElement();
        }

        writer.WriteEndElement();
    }

    static void WritePeripheral(XmlWriter writer, string name, string tag, string description, System.Collections.Generic.List<RegisterModel> registers)
    {
        writer.WriteStartElement("peripheral");
        writer.WriteElementString("name", name);
        writer.WriteElementString("tag", tag);
        writer.WriteElementString("description", description);
        writer.WriteElementString("groupName", name);

        writer.WriteStartElement("registers");
        foreach (var reg in registers)
        {
            WriteRegister(writer, reg);
        }
        writer.WriteEndElement();

        writer.WriteEndElement();
    }

    static void WriteChip(XmlWriter writer, string chipName, string hwVersion, string description, RegisterCollectionModel regCollection)
    {
        writer.WriteStartElement("chip");
        writer.WriteElementString("protocol", "uart");
        writer.WriteElementString("address", "0x87");
        writer.WriteElementString("name", chipName);
        writer.WriteElementString("hardwareversion", hwVersion);
        writer.WriteElementString("registerversion", "0");
        writer.WriteElementString("description", description);

        writer.WriteStartElement("peripherals");
        WritePeripheral(writer, "General", "General", "common registers", regCollection.General);
        WritePeripheral(writer, "BackDoor", "BackDoor", "backdoor registers", regCollection.BackDoor);
        writer.WriteEndElement();

        writer.WriteEndElement();
    }

    //static void Main()
    //{
    //    // 這裡需要手動從 MxxxxModel.cs 提取數據
    //    // 由於無法直接引用，我們需要創建一個佔位符
    //    Console.WriteLine("此程序需要手動填充數據或引用原始項目");
    //    Console.WriteLine("請使用 PowerShell 腳本替代方案");
    //}
}
