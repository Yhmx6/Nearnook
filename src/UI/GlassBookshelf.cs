using System;
using System.Collections.Generic;
using System.Linq;

namespace WhaleChat
{
    internal static class GlassBookshelf
    {
        internal static object Snapshot(List<Message> history)
        {
            var pages=SlowReading.Pages(history);
            return new {kind="bookshelf",status=ReadingDiscovery.Status(history)??"",books=ReadingDiscovery.Shelf(history).GroupBy(b=>b.Id).Select(g=>g.First()).Select(book=>{
                var read=pages.Where(p=>p.Reading.Book==book.Id).ToArray();
                return new {id=book.Id,title=book.Title,author=book.Author??"原创作品",region=book.Region??"中国",genre=book.Genre??(book.Author==null?"短篇故事":"中国古典文学"),credit=book.Credit,
                    total=book.Parts.Length,read=read.Select(p=>p.Reading.Part).Distinct().Count(),note=read.LastOrDefault()?.Reading.Feeling??"她还没有读到这里，等下一次翻开。",
                    chapters=book.Parts.Select((part,i)=>{
                        var page=read.LastOrDefault(p=>p.Reading.Part==i);
                        return new {index=i,title=part.Title,unlocked=page!=null,text=part.Text,quote=page?.Reading.Quote??"",feeling=page?.Reading.Feeling??"",
                            pageId=page?.MessageId,comment=page==null?"":SlowReading.LastComment(history,page)?.Text??""};
                    }).ToArray()};
            }).ToArray()};
        }
    }
}
