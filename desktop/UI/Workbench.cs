using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZeroEmbed {
    // Shared layout pieces for the desktop tools. Panels retain their state
    // when switching a tool's local tabs.
    internal static class Workbench {
        public static Grid Row(params FrameworkElement[] fields) {
            var g=U.Grid("a",string.Join(" 12 ",fields.Select(f=>"*")));
            for(int i=0;i<fields.Length;i++) g.Put(fields[i],0,2*i);
            return g;
        }
        public static Grid Bar(FrameworkElement caption, params FrameworkElement[] actions) {
            var g=U.Grid("a","* a");
            g.Put(caption);
            g.Put(U.Line(actions),0,1);
            return g;
        }
        public static ListBox List(string id) {
            var x=new ListBox { BorderThickness=new Thickness(0), Background=Brushes.Transparent,
                Padding=new Thickness(0), HorizontalContentAlignment=HorizontalAlignment.Stretch }.Id(id);
            x.SetResourceReference(Control.ForegroundProperty,"Ink");
            x.ItemContainerStyle=(Style)Application.Current.Resources[typeof(ListBoxItem)];
            x.Template=(ControlTemplate)Application.Current.Resources["logTemplate"];
            VirtualizingPanel.SetVirtualizationMode(x,VirtualizationMode.Recycling);
            ScrollViewer.SetHorizontalScrollBarVisibility(x,ScrollBarVisibility.Disabled);
            return x;
        }
        public static string Value(double n) { return n.ToString("G8",CultureInfo.InvariantCulture); }
        public static void Select(Button[] choices,int current) {
            for(int i=0;i<choices.Length;i++)
                choices[i].Style=(Style)Application.Current.Resources[i==current?"tonal":"ghost"];
        }
    }
    internal sealed partial class Bench {
        string OpenLocal(string filter) {
            var open=new OpenFileDialog { Filter=filter,CheckFileExists=true };
            return open.ShowDialog(this)==true?open.FileName:null;
        }
        void SaveText(string filter,string name,string content,bool bom=false) {
            var file=ChooseSave(filter,name);
            if(file==null)return;
            SafeFile.Text(file,w=>w.Write(content),bom);
            Notify("已保存 "+Path.GetFileName(file));
        }
        static void SetTone(TextBlock label,string key,string text) {
            label.SetResourceReference(TextBlock.ForegroundProperty,key);
            label.Text=text;label.ToolTip=text;
        }
    }
}
