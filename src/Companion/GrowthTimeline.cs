using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WhaleChat
{
    public sealed partial class CompanionSession
    {
        internal void LoadTimeline()
        {
            lock(gate){
                var rows=store.Load();
                var profile=CompanionProfiles.Read(store.CardPath);
                Messages=rows;Card=profile;Recall.Prune(rows);version++;
            }
        }
        internal void SettleProfileChanges()
        {
            var open=GrowthEngine.History(Messages).GroupBy(r=>r.Series).Select(g=>g.Last());
            if(open.Any(r=>r.Profile!=Card.ProfileRevisionId && (r.Stage=="adopted" || r.Stage=="trial")))Commit(BeginChange());
        }
        internal string RestoreProfile(string id,string expected)
        {
            lock(gate){
                Card=CompanionProfiles.Restore(store.CardPath,id,expected);version++;
                try{SettleProfileChanges();return "已恢复设定并保留历史版本。";}
                catch(Exception e){return "新版设定已保存，旧候选已失效。历史撤回回执稍后重试。"+e.GetBaseException().Message;}
            }
        }
    }

    internal sealed partial class NearWindow
    {
        const int TimelinePageSize=8;
        sealed class Moment
        {
            internal DateTime Time;
            internal string Title, Category, Field, Actor, State;
            internal bool Current;
            internal Action<StackPanel> Details;
        }
        List<Message> timelineRows;
        string timelineProfile;
        List<Moment> moments;
        int timelinePage;
        bool timelineError, directionView;
        TextBox correctionEditor;
        string correctionSource;
        static readonly string[] fields={"initiative","directness","exploration","draft-sharing"};
        static readonly string[] categories={"全部记录","她的设定","成长候选","跨日成长","人格枝条","自我练习","用户纠正"};
        void ConfigureTimeline()
        {
            var tabs=Get<TabControl>("CharacterTabs");
            var category=Get<ComboBox>("TimelineCategory");category.ItemsSource=categories;category.SelectedIndex=0;
            var field=Get<ComboBox>("TimelineField");field.ItemsSource=new[]{"全部分支"}.Concat(fields.Select(GrowthEngine.Label));field.SelectedIndex=0;
            category.SelectionChanged+=delegate{TimelineFilter();};field.SelectionChanged+=delegate{TimelineFilter();};
            Get<CheckBox>("TimelineCurrent").Click+=delegate{TimelineFilter();};
            Get<Button>("TimelinePrev").Click+=delegate{timelinePage--;RenderTimeline(true);};
            Get<Button>("TimelineNext").Click+=delegate{timelinePage++;RenderTimeline(true);};
            Get<Button>("TimelineLoad").Click+=delegate{LoadTimelinePage();};
            Get<Button>("TimelineTree").Click+=delegate{tabs.SelectedIndex=2;};
            Get<Button>("TimelineProfile").Click+=delegate{tabs.SelectedIndex=5;};
            Get<Button>("TimelineRole").Click+=delegate{Get<TabItem>("RoleplayTab").IsSelected=true;};
            Get<Button>("TimelineWork").Click+=delegate{directionView=!directionView;timelinePage=0;RenderTimeline(true);};
            Get<Button>("TreeTimeline").Click+=delegate{directionView=false;category.SelectedItem="人格枝条";Get<TabItem>("TimelineTab").IsSelected=true;};
            tabs.SelectionChanged+=delegate(object sender,SelectionChangedEventArgs e){
                if(e.OriginalSource==tabs && Get<TabItem>("TimelineTab").IsSelected)LoadTimelinePage();
            };
        }
        void TimelineFilter(){timelinePage=0;if(Get<TabItem>("TimelineTab").IsSelected)RenderTimeline(true);}
        void Notice(string text){Get<TextBlock>("TimelineNotice").Text=text;}
        void LoadTimelinePage()
        {
            try{
                life.LoadTimeline();timelineError=false;moments=null;Notice("");RenderTimeline(true);
            }catch(Exception e){
                timelineError=true;moments=null;timelineRows=null;
                Get<StackPanel>("TimelineEntries").Children.Clear();Get<TextBlock>("TimelineSummary").Text="";
                Get<TextBlock>("TimelineCount").Text="";Get<Button>("TimelinePrev").IsEnabled=Get<Button>("TimelineNext").IsEnabled=false;
                Notice("未能载入成长记录。可重新载入。"+e.GetBaseException().Message);
            }
        }
        static Button TimelineButton(string label,Action click)
        {
            var button=new Button{Content=label,HorizontalAlignment=HorizontalAlignment.Left};
            button.Click+=delegate{click();};return button;
        }
        void ChangeTimeline(Action saveChange,string success)
        {
            try{saveChange();RenderTimeline(true);Notice(success);}
            catch(Exception e){Notice("操作未保存。"+e.GetBaseException().Message);}
        }
        static string DateLabel(DateTime value)
        {
            return value.Year<1900?"初始基线":value.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        }
        void RenderTimeline(bool force)
        {
            if(timelineError)return;
            var rows=history();var profile=card();
            bool changed=moments==null || timelineRows!=rows || timelineProfile!=profile.ProfileRevisionId;
            if(!force && !changed)return;
            if(!force && correctionEditor!=null && correctionEditor.IsKeyboardFocusWithin && timelineProfile==profile.ProfileRevisionId &&
                !rows.Any(m=>m.GrowthCommand=="exclude" && m.GrowthTarget==correctionSource) &&
                SemanticLearning.Current(rows,profile).Any(p=>p.SourceId==correctionSource))return;
            correctionEditor=null;correctionSource=null;
            if(changed){moments=BuildMoments(rows,profile);timelineRows=rows;timelineProfile=profile.ProfileRevisionId;}
            var role=Roleplay.Current(rows);
            string status=role==null || role.Status=="ended"?"伴侣本体":(role.Status=="active"?"正在扮演":"已暂停扮演")+"「"+role.Definition.Name+"」";
            Get<TextBlock>("TimelineSummary").Text=status+"  ·  设定 v"+profile.ProfileVersion+"  ·  "+(profile.Deep.Learning.Enabled?"跨日学习已开启":"跨日学习已关闭");
            Get<TextBlock>("TimelineHeading").Text=directionView?"发展方向":"成长历程";
            Get<Button>("TimelineWork").Content=directionView?"返回成长历程":"发展方向";
            Get<WrapPanel>("TimelineFilters").Visibility=directionView?Visibility.Collapsed:Visibility.Visible;
            var panel=Get<StackPanel>("TimelineEntries");panel.Children.Clear();
            var previous=Get<Button>("TimelinePrev");var next=Get<Button>("TimelineNext");var count=Get<TextBlock>("TimelineCount");
            previous.Visibility=next.Visibility=count.Visibility=directionView?Visibility.Collapsed:Visibility.Visible;
            if(directionView){ShowDevelopment(panel,rows,profile);((Expander)panel.Children[0]).IsExpanded=true;return;}
            int index=Get<ComboBox>("TimelineField").SelectedIndex;
            string category=Get<ComboBox>("TimelineCategory").SelectedItem as string;
            var selected=moments.Where(m=>(category==categories[0] || m.Category==category) && (index<=0 || m.Field==fields[index-1]) &&
                (Get<CheckBox>("TimelineCurrent").IsChecked!=true || m.Current)).ToList();
            int pages=Math.Max(1,(selected.Count+TimelinePageSize-1)/TimelinePageSize);
            timelinePage=Math.Max(0,Math.Min(timelinePage,pages-1));previous.IsEnabled=timelinePage>0;next.IsEnabled=timelinePage+1<pages;
            count.Text=(timelinePage+1)+" / "+pages+" 页 · "+selected.Count+" 条";
            if(moments.All(m=>m.Category=="她的设定"))panel.Children.Add(Wrap("还没有自主成长记录。符合条件的反馈和选择会出现在这里。"));
            else if(selected.Count==0)panel.Children.Add(Wrap("这个范围内没有记录，可更换分支或记录类型。"));
            foreach(var m in selected.Skip(timelinePage*TimelinePageSize).Take(TimelinePageSize)){
                var header=new StackPanel();
                header.Children.Add(new TextBlock{Text=DateLabel(m.Time)+"  ·  "+m.Actor+"  ·  "+m.State,FontSize=12,Foreground=(Brush)View.FindResource("SecondaryInk"),TextWrapping=TextWrapping.Wrap});
                header.Children.Add(new TextBlock{Text=m.Title,FontSize=16,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,2)});
                var item=new Expander{Header=header,Margin=new Thickness(0,7,0,5),HorizontalContentAlignment=HorizontalAlignment.Stretch};
                item.Expanded+=delegate(object sender,RoutedEventArgs e){if(e.OriginalSource!=item || item.Content!=null)return;var detail=new StackPanel{Margin=new Thickness(20,3,2,5)};m.Details(detail);item.Content=detail;};
                panel.Children.Add(item);
            }
            Get<ScrollViewer>("TimelineScroll").ScrollToTop();
        }

        sealed class TimelineSources
        {
            internal List<Message> Rows;
            internal Dictionary<string,Message> Ids;
            internal HashSet<string> Excluded, Eligible;
            internal TimelineSources(List<Message> rows,PersonaCard card)
            {
                Rows=rows;Ids=rows.ToDictionary(m=>m.MessageId);
                foreach(var m in rows.Where(m=>m.OwnChoice!=null))Ids[m.OwnChoice.Id]=m;
                Excluded=new HashSet<string>(rows.Where(m=>m.GrowthCommand=="exclude").Select(m=>m.GrowthTarget));
                Eligible=new HashSet<string>(SemanticLearning.Current(rows,card).Select(p=>p.SourceId));
                Eligible.ExceptWith(Excluded);
            }
        }
        void AddSource(StackPanel detail,string label,string id,TimelineSources data,PersonaCard profile)
        {
            if(string.IsNullOrEmpty(id))return;
            Message source;
            if(!data.Ids.TryGetValue(id.Split('@')[0],out source)){detail.Children.Add(Wrap(label+" · 原始记录不可用"));return;}
            if(source.ContextBlocked || data.Excluded.Contains(source.MessageId) || source.OwnChoice!=null && source.OwnChoice.Revoked){
                detail.Children.Add(Wrap(label+" · 依据已排除或失效"));return;
            }
            var link=new Expander{Header=Wrap(label+" · "+DateLabel(source.When)+" · 查看来源")};
            link.Expanded+=delegate(object sender,RoutedEventArgs e){
                if(e.OriginalSource!=link || link.Content!=null)return;
                var box=new StackPanel{Margin=new Thickness(10,0,0,8)};
                box.Children.Add(Wrap((source.ConsoleEvent?"记录":source.Mine?"你的原话":"DeepSeek娘的原话")+" · "+source.MessageId+" · v"+source.Revision));
                string value=source.Text;
                if(source.Reading!=null)value=SlowReading.Position(source,data.Rows)+"。"+source.Reading.Feeling;
                else if(source.Practice!=null)value=source.Practice.Note??source.ActivityDescription;
                else if(source.GrowthCommand!=null)value=source.GrowthCorrection??CommandLabel(source.GrowthCommand);
                else if(source.Journal!=null)value=source.Journal.Caption;
                else if(source.Growth!=null)value=GrowthEngine.Label(source.Growth.Field)+" · "+StageLabel(source.Growth.Stage)+"。"+source.Growth.Reason;
                if(!string.IsNullOrWhiteSpace(value))box.Children.Add(Wrap(value));
                var fragment=data.Rows.Select(row=>row.Proposal).FirstOrDefault(p=>p!=null && p.SourceId==source.MessageId && p.QuoteStart.HasValue && SemanticLearning.MatchesSource(p,source));
                if(fragment!=null)box.Children.Add(Wrap("用于成长的原话片段 · "+fragment.Quote));
                if(source.Reading!=null && source.Reading.RevisitedId!=null)AddSource(box,"重读的开篇",source.Reading.RevisitedId,data,profile);
                if(source.OwnChoice!=null)AddSource(box,"当时的比较",source.OwnChoice.SourceId,data,profile);
                if(data.Eligible.Contains(source.MessageId)){
                    box.Children.Add(TimelineButton("排除这条依据",()=>ChangeTimeline(()=>life.CorrectGrowth("exclude",source.MessageId,profile.ProfileRevisionId),"已排除这条依据。")));
                    var correction=new Expander{Header="纠正对这条反馈的理解"};
                    var form=new StackPanel();form.Children.Add(Wrap("记录你的说明，同时排除旧理解。"));
                    var input=new TextBox{MaxLength=400,MinHeight=46,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap};
                    System.Windows.Automation.AutomationProperties.SetName(input,"纠正说明");
                    input.GotKeyboardFocus+=delegate{correctionEditor=input;correctionSource=source.MessageId;};
                    form.Children.Add(input);
                    form.Children.Add(TimelineButton("保存纠正",()=>ChangeTimeline(()=>life.CorrectGrowth("exclude",source.MessageId,profile.ProfileRevisionId,input.Text.Trim()),"已保存说明，旧依据已退出学习。")));
                    correction.Content=form;box.Children.Add(correction);
                }
                link.Content=box;
            };
            detail.Children.Add(link);
        }
        static string CommandLabel(string command)
        {
            switch(command){case "approve":return "确认具体表现";case "reject":return "否决此次表现";case "undo":return "恢复此次变化前的表现";default:return "排除成长依据";}
        }
        internal static string StageLabel(string stage){switch(stage){case "trial":return "试行";case "adopted":return "采用";case "rejected":return "否决";default:return "撤回";}}
        static Dictionary<string,string> Values(CompanionProfileSnapshot s)
        {
            var l=s.Deep.Learning;
            return new Dictionary<string,string>{{"角色名",s.Deep.Name},{"设定年龄",s.Deep.Age.HasValue?s.Deep.Age.ToString():""},{"外貌",s.Deep.Appearance},
                {"身份设定",s.Identity},{"性格",s.Nature},{"自我认知",s.Self},{"口癖",s.Voice},{"兴趣",s.Interests},{"价值取向",s.Deep.Values},
                {"跨日学习",l.Enabled?"开启":"关闭"},{"锁定方向",string.Join("、",l.LockedDimensions.Select(GrowthEngine.Label))},
                {"证据门槛",l.MinEvidence+" 条 / "+l.MinDays+" 天 / "+l.MinContexts+" 个情境"},{"变化上限",l.SingleStep+" / "+l.WeeklyLimit+" / "+l.BaselineLimit}};
        }
        static string Display(string value){return string.IsNullOrEmpty(value)?"未设置":value;}
        List<Moment> BuildMoments(List<Message> rows,PersonaCard profile)
        {
            var list=new List<Moment>();var data=new TimelineSources(rows,profile);
            var growth=GrowthEngine.Active(rows,profile);
            var active=new HashSet<string>(growth.Select(r=>r.Id));
            var liveSeries=new HashSet<string>(growth.Select(r=>r.Series));
            var used=new HashSet<string>(GrowthEngine.History(rows).SelectMany(r=>r.Supports));
            var branches=CharacterState.Build(rows,DateTime.UtcNow).Branches.SelectMany(b=>b.Sources.Select(s=>new{Source=s.MessageId,Branch=b}))
                .ToDictionary(pair=>pair.Source,pair=>pair.Branch);
            var reflections=ReflectionEngine.Current(rows,DateTime.UtcNow);
            var tastes=OwnTaste.Build(rows,DateTime.UtcNow);
            foreach(var r in profile.ProfileHistory){
                var previous=profile.ProfileHistory.FirstOrDefault(v=>v.Id==r.ParentId);
                bool current=r.Id==profile.ProfileRevisionId;
                list.Add(new Moment{Time=r.When,Category="她的设定",Actor=r.Number==0?"基线":"用户",Current=current,State=current?"当前设定":"历史设定",
                    Title=(r.RestoredFrom!=null?"恢复她的设定":"她的设定")+" · v"+r.Number,Details=panel=>{
                        if(r.RestoredFrom!=null){var original=profile.ProfileHistory.FirstOrDefault(v=>v.Id==r.RestoredFrom);panel.Children.Add(Wrap("从版本 "+(original==null?r.RestoredFrom:original.Number.ToString())+" 恢复，已另存为新修订。"));}
                        var before=previous==null?null:Values(previous.Snapshot);
                        var changes=Values(r.Snapshot).Where(p=>before==null || before[p.Key]!=p.Value).ToList();
                        foreach(var p in changes)panel.Children.Add(Wrap(p.Key+" · "+(before==null?"":Display(before[p.Key])+" → ")+Display(p.Value)));
                        if(changes.Count==0)panel.Children.Add(Wrap("本次保存的设定值与上一版相同。"));
                        var snapshot=new StackPanel();snapshot.Children.Add(Wrap("保存记录 · "+r.Id));
                        foreach(var p in Values(r.Snapshot))snapshot.Children.Add(Wrap(p.Key+" · "+Display(p.Value)));
                        panel.Children.Add(new Expander{Header="查看当时保存的完整设定",Content=snapshot});
                        if(!current){
                            var confirm=new Expander{Header="恢复这个设定版本"};var body=new StackPanel();
                            body.Children.Add(Wrap("将此版设定和学习开关另存为新版本。旧版本下的候选与试行退出当前画像。"));
                            body.Children.Add(TimelineButton("确认恢复为新版本",()=>{
                                try{string outcome=life.RestoreProfile(r.Id,profile.ProfileRevisionId);LoadProfileEditor();RenderTimeline(true);Notice(outcome);}
                                catch(Exception error){Notice("设定未恢复。"+error.GetBaseException().Message);}
                            }));
                            confirm.Content=body;panel.Children.Add(confirm);
                        }
                    }});
            }
            foreach(var m in rows){
                if(m.Reading!=null && m.Reading.InfluenceProfile!=null && (data.Eligible.Contains(m.MessageId) || used.Contains(m.MessageId))){
                    bool current=data.Eligible.Contains(m.MessageId) && !used.Contains(m.MessageId);
                    list.Add(new Moment{Time=m.When,Category="成长候选",Actor="DeepSeek娘",Field="exploration",Current=current,
                        State=current?"观察中":data.Eligible.Contains(m.MessageId)?"已用于修订":"历史依据",Title="重读《"+SlowReading.Book(m.Reading.Book,rows).Title+"》",
                        Details=panel=>AddSource(panel,"她的阅读短笺",m.MessageId,data,profile)});
                }
                if(m.Proposal!=null){
                    var p=m.Proposal;bool valid=data.Eligible.Contains(p.SourceId);
                    list.Add(new Moment{Time=m.When,Category="成长候选",Actor="DeepSeek娘",Field=p.Field,Current=valid && !used.Contains(p.SourceId),State=!valid?"历史依据":used.Contains(p.SourceId)?"已用于修订":"观察中",
                        Title=p.Field=="situated-choice"?"一次自主选择":GrowthEngine.Label(p.Field)+"的反馈",Details=panel=>{
                            panel.Children.Add(Wrap("适用情境 · "+p.Condition+"。这是一条观察。"));AddSource(panel,"原始依据",p.SourceId,data,profile);}});
                }
                if(m.Growth!=null){
                    var r=m.Growth;bool live=active.Contains(r.Id);
                    list.Add(new Moment{Time=m.When,Category="跨日成长",Field=r.Field,Actor=r.Stage=="withdrawn" || r.Stage=="rejected"?"修订记录":"DeepSeek娘",Current=live,State=live?"当前生效":r.Stage=="withdrawn"?"已撤回":r.Stage=="rejected"?"已否决":"历史阶段",
                        Title=GrowthEngine.Label(r.Field)+" · "+StageLabel(r.Stage),Details=panel=>{
                            panel.Children.Add(Wrap("基线偏移 "+r.Before.ToString("0.###")+" → "+r.After.ToString("0.###")));
                            panel.Children.Add(Wrap(r.Reason+"。适用情境 · "+string.Join("、",r.Contexts)));
                            foreach(var id in r.Supports)AddSource(panel,"支持依据",id,data,profile);
                            if(r.CounterContext!=null)panel.Children.Add(Wrap("反例情境 · "+r.CounterContext));
                            string effect=r.EffectId;
                            if(effect==null && live){var reply=rows.LastOrDefault(x=>x.GrowthUse==r.Series && !x.ContextBlocked);if(reply!=null)effect=reply.MessageId;}
                            if(effect==null)panel.Children.Add(Wrap("本次修订尚无已记录的行为回执。"));else AddSource(panel,"实际表现",effect,data,profile);
                            AddSource(panel,"用户操作",r.FeedbackId,data,profile);
                            if(live)panel.Children.Add(TimelineButton("恢复到此次变化前",()=>ChangeTimeline(()=>life.CorrectGrowth("undo",r.Series,profile.ProfileRevisionId),"已撤回这次变化。")));
                        }});
                }
                if(m.GrowthCommand!=null){
                    Message actedOn;data.Ids.TryGetValue(m.GrowthTarget,out actedOn);
                    var related=rows.FirstOrDefault(x=>x.Growth!=null && (x.Growth.Series==m.GrowthTarget || actedOn!=null && x.Growth.Series==actedOn.GrowthUse));
                    var observation=rows.FirstOrDefault(x=>x.Proposal!=null && x.Proposal.SourceId==m.GrowthTarget);
                    string field=related!=null?related.Growth.Field:observation!=null?observation.Proposal.Field:actedOn!=null && actedOn.Reading!=null?"exploration":null;
                    list.Add(new Moment{Time=m.When,Category="用户纠正",Field=field,Actor="用户",State="已记录",Title=m.GrowthCorrection==null?CommandLabel(m.GrowthCommand):"纠正对反馈的理解",Details=panel=>{
                        if(m.GrowthCorrection!=null)panel.Children.Add(Wrap(m.GrowthCorrection));
                        if(related!=null)AddSource(panel,"对应变化",related.MessageId,data,profile);
                        if(actedOn!=null)AddSource(panel,"对应来源",m.GrowthTarget,data,profile);
                        AddSource(panel,"操作记录",m.MessageId,data,profile);}});
                }
                if(m.OwnChoice!=null && ScopePolicy.IsCompanion(m)){
                    var choice=m.OwnChoice;
                    var stance=tastes.FirstOrDefault(t=>t.Domain==choice.Domain && t.Subject==choice.Options[choice.Selected]);
                    bool usable=!m.ContextBlocked && !choice.Revoked && stance!=null && stance.Support.Any(s=>s.MessageId==m.MessageId);
                    list.Add(new Moment{Time=m.When,Category="人格枝条",Actor="DeepSeek娘",Current=usable && stance.Stage!="休眠" && stance.Stage!="已淡去",
                        State=choice.Revoked || m.ContextBlocked?"已撤回":"选择记录",Title=choice.Revoked || m.ContextBlocked?"一次已撤回的选择":choice.Domain+" · 选了《"+choice.Options[choice.Selected]+"》",
                        Details=panel=>{
                            if(usable){panel.Children.Add(Wrap("当时的判断 · "+choice.Reason));panel.Children.Add(Wrap("当前枝条 · "+stance.Direction+"，"+stance.Stage));
                                foreach(var other in stance.Counter)AddSource(panel,"不同选择",other.MessageId,data,profile);}
                            AddSource(panel,"当时的比较",choice.Id,data,profile);
                        }});
                }
                if(m.Reflection!=null){
                    var n=m.Reflection;bool live=reflections.Contains(n) && ReflectionEngine.Stage(n,DateTime.UtcNow)=="有效";
                    list.Add(new Moment{Time=m.When,Category="人格枝条",Actor="DeepSeek娘",Current=live,State=n.Withdrawn?"已撤回":live?"当前生效":"历史枝条",
                        Title=n.Withdrawn?"已撤回的反思":n.Statement,Details=panel=>{
                            panel.Children.Add(Wrap("第 "+n.Version+" 次整理 · "+(n.Withdrawn?"来源已失效":n.Reason)));
                            foreach(var id in n.Supports)AddSource(panel,"支持依据",id,data,profile);
                            foreach(var id in n.Counters)AddSource(panel,"反例",id,data,profile);}});
                }else if(m.Branch!=null && ScopePolicy.IsCompanion(m)){
                    GrowthBranch branch;bool latest=branches.TryGetValue(m.MessageId,out branch) && branch.Sources.Last().MessageId==m.MessageId;
                    list.Add(new Moment{Time=m.When,Category="人格枝条",Actor="DeepSeek娘",Current=latest && branch.Stage!="休眠",
                        State=latest?branch.Stage:"历史观察",Title=m.Branch,
                        Details=panel=>AddSource(panel,"当时的对话",m.MessageId,data,profile)});
                }
                if(m.Practice!=null){
                    var p=m.Practice;bool valid=!m.ContextBlocked && liveSeries.Contains(p.Series) && Agency.ValidGoal(rows,m);
                    list.Add(new Moment{Time=m.When,Category="自我练习",Field=p.Field,Actor="DeepSeek娘",Current=valid && (m.ActivityState=="ready" || m.ActivityState=="running" || m.ActivityState=="paused"),State=valid?"已提出":"已失效",
                        Title=DevelopmentDirection.TitleFor(p.Executor),Details=panel=>{panel.Children.Add(Wrap(valid?m.Goal.Basis:"这项练习的依据已失效。"));AddSource(panel,"练习材料",p.MaterialId,data,profile);}});
                    bool latest=rows.Last(x=>x.Practice!=null && x.Practice.Series==p.Series).MessageId==m.MessageId;
                    if(p.Saved.HasValue || p.Assessment=="stop")list.Add(new Moment{Time=p.Saved??m.When,Category="自我练习",Field=p.Field,Actor="DeepSeek娘",Current=valid && latest && p.Saved.HasValue && p.Feedback!="stop" && p.Feedback!="revise",State=valid?(p.Saved.HasValue?"已保存":"已放下"):"已失效",
                        Title=DevelopmentDirection.TitleFor(p.Executor)+" · 结果",Details=panel=>{
                            if(valid){panel.Children.Add(Wrap(p.Note??p.Explanation));if(p.Note!=null)panel.Children.Add(Wrap(p.Explanation));panel.Children.Add(Wrap("当前下一步 · "+m.Goal.NextStep));}
                            AddSource(panel,"练习材料",p.MaterialId,data,profile);AddSource(panel,"相反选择",p.CounterSource,data,profile);}});
                    if(p.Reviewed.HasValue)list.Add(new Moment{Time=p.Reviewed.Value,Category="用户纠正",Field=p.Field,Actor="用户",State="已记录",Title="练习反馈 · "+(p.Feedback=="keep"?"保留":p.Feedback=="revise"?"调整":"停止"),
                        Details=panel=>AddSource(panel,"对应练习",m.MessageId,data,profile)});
                }
            }
            return list.AsEnumerable().Reverse().OrderByDescending(m=>m.Time).ToList();
        }
    }
}

