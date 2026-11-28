using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace WhaleChat
{
    public sealed partial class CompanionSession
    {
        public void CorrectGrowth(string command,string target,string expectedProfile){CorrectGrowth(command,target,expectedProfile,null);}
        internal void CorrectGrowth(string command,string target,string expectedProfile,string explanation)
        {
            if(explanation!=null && (command!="exclude" || string.IsNullOrWhiteSpace(explanation) || explanation.Length>400))throw new ArgumentException("请填写 1–400 字的纠正说明。");
            lock(gate){
                if(disposed)throw new ObjectDisposedException("CompanionSession");
                var current=CompanionProfiles.Read(store.CardPath);
                if(current.ProfileRevisionId!=expectedProfile)throw new InvalidOperationException("设定已改变，请重新载入。");
                var prior=Messages.FirstOrDefault(m=>m.GrowthCommand==command && m.GrowthTarget==target);
                if(prior!=null){
                    if(prior.GrowthCorrection!=explanation)throw new InvalidOperationException("这条依据已有其他纠正记录，请重新载入。");
                    return;
                }
                var active=GrowthEngine.Active(Messages,current);
                bool allowed=false;
                if(command=="exclude")allowed=SemanticLearning.Current(Messages,current).Any(p=>p.SourceId==target);
                if(command=="undo" || command=="reject")allowed=active.Any(r=>r.Series==target);
                if(command=="approve")allowed=Messages.Any(m=>m.MessageId==target && !m.ContextBlocked &&
                    active.Any(r=>r.Series==m.GrowthUse && r.Stage=="trial"));
                if(!allowed)throw new InvalidOperationException("这条依据或试行已失效。");
                var next=BeginChange();
                next.Add(new Message(true,""){ConsoleEvent=true,GrowthCommand=command,GrowthTarget=target,GrowthProfile=expectedProfile,GrowthCorrection=explanation});
                Commit(next);
            }
        }
    }

    internal sealed partial class NearWindow
    {
        Button Correction(string title,string command,string target,PersonaCard profile,TextBlock status)
        {
            var button=new Button{Content=title,Margin=new Thickness(0,3,8,4),Padding=new Thickness(8,3,8,3),HorizontalAlignment=HorizontalAlignment.Left};
            button.Click+=delegate{
                try{life.CorrectGrowth(command,target,profile.ProfileRevisionId);Refresh();}
                catch(Exception error){status.Text="操作未保存："+error.GetBaseException().Message;}
            };
            return button;
        }
        void ShowDevelopment(StackPanel panel,List<Message> rows,PersonaCard profile)
        {
            var body=new StackPanel();var status=Wrap("");body.Children.Add(status);
            var options=DevelopmentDirection.Options(rows,profile,DateTime.UtcNow);
            if(options.Count==0)body.Children.Add(Wrap("目前没有待练习的成长方向。"));
            for(int i=0;i<options.Count;i++){
                var option=options[i];
                body.Children.Add(Wrap((i==0?"主要方向 · ":"候选方向 · ")+GrowthEngine.Label(option.Growth.Field)+" · "+option.Title));
                if(option.NeedsWork && option.Material==null)body.Children.Add(Wrap("等待可用材料。需要适用情境中的独立选择或已保存的照片页。"));
            }
            var activeSeries=new HashSet<string>(GrowthEngine.Active(rows,profile).Select(r=>r.Series));
            foreach(var row in rows.Where(m=>m.Practice!=null).Reverse().Take(12)){
                var page=row.Practice;var detail=new StackPanel();
                bool valid=!row.ContextBlocked && activeSeries.Contains(page.Series) && Agency.ValidGoal(rows,row);
                string state=!valid?"依据已撤回":row.ActivityState=="abandoned"?"已放下":page.Feedback=="stop"?"已停止":page.Feedback=="keep"?"已保留":
                    page.Feedback=="revise"?(page.Edition==1?"已提出调整":"本轮已结束"):page.Saved.HasValue?"已保存，待反馈":row.ActivityState=="paused"?"已让开":"待完成";
                if(valid){
                    detail.Children.Add(Wrap(row.Goal.Basis));
                    if(page.Note!=null)detail.Children.Add(Wrap(page.Note));
                    detail.Children.Add(Wrap("下一步："+row.Goal.NextStep));
                    if(page.Explanation!=null)detail.Children.Add(Wrap("她的判断："+page.Explanation));
                    if(page.Feedback==null && row.ActivityState!="abandoned" && rows.Last(m=>m.Practice!=null && m.Practice.Series==page.Series).MessageId==row.MessageId){
                        foreach(var action in page.Saved.HasValue?new[]{"keep","revise","stop"}:new[]{"stop"}){
                            string feedback=action;
                            var button=new Button{Content=feedback=="keep"?"这次做法合适":feedback=="revise"?"我希望调整":"停止这个方向",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,3,0,3)};
                            button.Click+=delegate{try{life.ReviewPractice(row.MessageId,feedback);Refresh();}catch(Exception ex){status.Text="反馈未保存："+ex.GetBaseException().Message;}};
                            detail.Children.Add(button);
                        }
                    }
                }
                body.Children.Add(new Expander{Header=DevelopmentDirection.TitleFor(page.Executor)+" · "+state,Content=detail});
            }
            panel.Children.Add(new Expander{Header="发展方向与自我练习",Content=body});
        }
        void ShowGrowth(StackPanel panel,List<Message> rows,PersonaCard profile)
        {
            var body=new StackPanel();var status=Wrap("");
            body.Children.Add(status);
            var active=GrowthEngine.Active(rows,profile);
            var history=GrowthEngine.History(rows).Reverse().Take(20).ToList();
            if(history.Count==0)body.Children.Add(Wrap(profile.Deep.Learning.Enabled?"正在积累跨日反馈。":"可在预设人格卡开启跨日学习，并选择允许变化的字段。"));
            foreach(var pending in GrowthEngine.Pending(rows,profile,DateTime.UtcNow))body.Children.Add(Wrap(pending));
            foreach(var r in history){
                string stage=r.Stage=="trial"?"试行":r.Stage=="adopted"?"已采用":r.Stage=="rejected"?"已否决":"已撤回";
                var detail=new StackPanel();
                detail.Children.Add(Wrap(r.Reason+"。适用情境："+string.Join("、",r.Contexts)));
                if(r.CounterContext!=null)detail.Children.Add(Wrap("这次不合适的情境："+r.CounterContext+"。同一设定下再次整理时，会排除这个情境。"));
                detail.Children.Add(Wrap("基线偏移 "+r.Before.ToString("0.###")+" → "+r.After.ToString("0.###")+" · "+r.Day+" · "+r.Zone));
                foreach(string id in r.Supports){
                    var source=rows.FirstOrDefault(m=>m.MessageId==id);
                    detail.Children.Add(Wrap(source==null||source.ContextBlocked||rows.Any(m=>m.GrowthCommand=="exclude"&&m.GrowthTarget==id)?"依据已失效":source.Reading==null?source.Text:SlowReading.Position(source,rows)+"。"+source.Reading.Feeling));
                }
                var effect=rows.LastOrDefault(m=>m.GrowthUse==r.Series && !m.ContextBlocked);
                if(effect!=null)detail.Children.Add(Wrap("实际表现："+effect.Text));
                if(active.Any(a=>a.Id==r.Id)){
                    if(effect!=null && r.Stage=="trial"){
                        if(rows.Any(m=>m.GrowthCommand=="approve" && m.GrowthTarget==effect.MessageId))detail.Children.Add(Wrap("已确认，等待下一次可用整理额度。"));
                        else detail.Children.Add(Correction("这次适合，保留这个方向","approve",effect.MessageId,profile,status));
                        detail.Children.Add(Correction("这次不适合","reject",r.Series,profile,status));
                    }
                    detail.Children.Add(Correction("恢复到此次变化前","undo",r.Series,profile,status));
                }
                body.Children.Add(new Expander{Header=GrowthEngine.Label(r.Field)+" · "+stage,Content=detail});
            }
            panel.Children.Add(new Expander{Header="跨日成长 · "+active.Count+" 项生效",Content=body});
        }
    }
}
