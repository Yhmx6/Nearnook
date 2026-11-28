using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace WhaleChat
{
    internal static class EverydaySimilarity
    {
        // The caller has already checked scope, local dates, withdrawal and explicit reference.
        // Embeddings suggest a clarification; they never identify a confirmed event on their own.
        internal const string Instruction="Instruct: Given a Chinese personal conversation query, retrieve past events that answer the query.\nQuery: ";
        const int MaxCandidates=8;
        const double MinScore=0.50;
        const double SingleCandidateScore=0.57;
        const double MinSeparation=0.10;

        static double Similarity(float[] left,float[] right)
        {
            if(left==null || right==null || left.Length!=1024 || right.Length!=left.Length)return double.NaN;
            double product=0,leftNorm=0,rightNorm=0;
            for(int i=0;i<left.Length;i++){
                double x=left[i],y=right[i];
                product+=x*y;leftNorm+=x*x;rightNorm+=y*y;
            }
            return product/Math.Sqrt(leftNorm*rightNorm);
        }

        internal static async Task<List<Message>> Suggest(ILocalVectors vectors,string query,List<Message> candidates,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var none=new List<Message>();
            if(vectors==null || !vectors.Installed || string.IsNullOrWhiteSpace(query) || query.Length>350 ||
                candidates==null || candidates.Count==0 || candidates.Count>MaxCandidates)return none;
            // Never drop a competing candidate and then declare the remaining one unambiguous.
            if(candidates.Any(m=>m==null || !m.Mine || m.ConsoleEvent || m.ContextBlocked || m.MemoryTier=="removed" ||
                m.Scope!="companion" || m.RoleplaySessionId!=null || m.PhotoPreviews!=null ||
                string.IsNullOrWhiteSpace(m.Text) || m.Text.Length>480 || EverydayClues.Excluded(m.Text)))return none;

            using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(token)){
                deadline.CancelAfter(TimeSpan.FromSeconds(12));
                try{
                    // Encode only this turn's allowed candidates. Nothing is saved to the archive vector cache.
                    var queryVectors=await vectors.Encode(new[]{Instruction+query},deadline.Token).ConfigureAwait(false);
                    if(queryVectors==null || queryVectors.Length!=1)return none;
                    var ranked=new List<KeyValuePair<Message,double>>();
                    for(int i=0;i<candidates.Count;i+=4){
                        var batch=candidates.Skip(i).Take(4).ToArray();
                        var docs=await vectors.Encode(batch.Select(m=>m.Text).ToArray(),deadline.Token).ConfigureAwait(false);
                        if(docs==null || docs.Length!=batch.Length)return none;
                        for(int j=0;j<batch.Length;j++){
                            double score=Similarity(queryVectors[0],docs[j]);
                            if(double.IsNaN(score) || double.IsInfinity(score))return none;
                            ranked.Add(new KeyValuePair<Message,double>(batch[j],score));
                        }
                    }
                    deadline.Token.ThrowIfCancellationRequested();
                    var order=ranked.OrderByDescending(pair=>pair.Value).ToList();
                    if(order.Count==1)return order[0].Value>=SingleCandidateScore ? new List<Message>{order[0].Key} : none;
                    if(order[0].Value<MinScore)return none;
                    if(order[0].Value-order[1].Value>=MinSeparation)return new List<Message>{order[0].Key};
                    if(order[1].Value<MinScore || order.Count>2 && order[1].Value-order[2].Value<MinSeparation)return none;
                    return new List<Message>{order[0].Key,order[1].Key};
                }
                catch(OperationCanceledException){token.ThrowIfCancellationRequested();}
                catch(InvalidDataException){}
                catch(IOException){}
                catch(HttpRequestException){}
                catch(SocketException){}
                catch(Win32Exception){}
                catch(InvalidOperationException){}
                catch(ArgumentException){}
            }
            return none;
        }
    }
}
