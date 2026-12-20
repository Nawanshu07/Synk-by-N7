using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class App {
    readonly List<Func<Clause>> conditionRows=new List<Func<Clause>>();
    void AddCondition(Clause clause) {
        var host=Get<StackPanel>("Clauses");
        var row=new StackPanel {Margin=new Thickness(0,0,0,16)};
        var header=new DockPanel();
        var op=new ComboBox {Width=85,ItemsSource=new[]{"AND","OR"},SelectedIndex=clause.Or?1:0,Margin=new Thickness(0,0,8,0)};
        var kind=new ComboBox {ItemsSource=Flow.Checks};
        var remove=new Button {Content="×",ToolTip="Remove check",FontSize=16,Padding=new Thickness(10,2,10,2),Margin=new Thickness(8,0,0,0)};
        DockPanel.SetDock(remove,Dock.Right);
        header.Children.Add(remove);header.Children.Add(op);header.Children.Add(kind);
        var operand=new DockPanel {Margin=new Thickness(0,8,0,0)};
        var choose=new Button {Content="Choose…",Margin=new Thickness(8,0,0,0)};
        var text=new TextBox();
        var values=new ComboBox();
        DockPanel.SetDock(choose,Dock.Right);
        operand.Children.Add(choose);
        var fields=new Grid();
        fields.Children.Add(text);fields.Children.Add(values);
        operand.Children.Add(fields);
        row.Children.Add(header);row.Children.Add(operand);
        host.Children.Add(row);
        kind.SelectionChanged+=delegate {
            int k=kind.SelectedIndex;
            var options=Values(k);
            values.ItemsSource=options;
            values.Visibility=options==null?Visibility.Collapsed:Visibility.Visible;
            text.Visibility=options==null?Visibility.Visible:Visibility.Collapsed;
            choose.Visibility=k==0||k==1||k==5?Visibility.Visible:Visibility.Collapsed;
            text.Text="";
            text.ToolTip=k==7||k==8 ? "Local time in HH:mm" : Flow.Checks[k];
            values.SelectedIndex=0;
        };
        kind.SelectedIndex=clause.Check;
        if(Values(clause.Check)==null) text.Text=clause.Value??"";
        else if(clause.Value!=null) values.SelectedIndex=int.Parse(clause.Value);
        choose.Click+=delegate {
            if(kind.SelectedIndex==0) {
                using(var dialog=new System.Windows.Forms.FolderBrowserDialog())
                    if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK) text.Text=dialog.SelectedPath;
            } else {
                bool app=kind.SelectedIndex==5;
                var dialog=new OpenFileDialog {Filter=app?"Application|*.exe":"All files|*.*"};
                if(dialog.ShowDialog(window)==true) text.Text=app?System.IO.Path.GetFileName(dialog.FileName):dialog.FileName;
            }
        };
        Func<Clause> read=()=>new Clause {Or=op.SelectedIndex==1,Check=kind.SelectedIndex,
            Value=values.ItemsSource==null?text.Text.Trim():values.SelectedIndex.ToString()};
        conditionRows.Add(read);
        remove.Click+=delegate {host.Children.Remove(row);conditionRows.Remove(read);};
        if(host.IsVisible) {row.BringIntoView();kind.Focus();}
    }
}
