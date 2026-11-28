using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.Serialization;

namespace WhaleChat
{
    // Compile once per contract type. Immutable leaves are shared, mutable arrays
    // and nested contracts are detached. Equality sees exactly the on-disk members.
    internal static class MessageGraph
    {
        public static T Clone<T>(T value) => value == null ? default(T) : Plan<T>.Copy(value);
        public static bool Equal<T>(T left, T right) =>
            ReferenceEquals(left, right) || (left != null && right != null && Plan<T>.Same(left, right));

        static T[] CopyArray<T>(T[] source) => source == null ? null : source.Select(Clone).ToArray();
        static bool SameArray<T>(T[] a, T[] b)
        {
            if (ReferenceEquals(a,b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i=0; i<a.Length; i++) if (!Equal(a[i], b[i])) return false;
            return true;
        }
        static bool SameArchiveDate(DateTime? left, DateTime? right)
        {
            if (!left.HasValue || !right.HasValue) return left.HasValue == right.HasValue;
            // DataContract JSON stores Unix milliseconds. An in-memory UtcNow can
            // contain additional ticks, which must not advance a no-op generation.
            var a=left.Value; var b=right.Value;
            const long epoch=621355968000000000L;
            return (a.Kind==DateTimeKind.Utc)==(b.Kind==DateTimeKind.Utc) &&
                (a.ToUniversalTime().Ticks-epoch)/TimeSpan.TicksPerMillisecond ==
                (b.ToUniversalTime().Ticks-epoch)/TimeSpan.TicksPerMillisecond;
        }
        static Expression Operation(string name, Type type, params Expression[] args) =>
            Expression.Call(typeof(MessageGraph), name, new[] { type }, args);

        static class Plan<T>
        {
            internal static readonly Func<T,T> Copy;
            internal static readonly Func<T,T,bool> Same;
            static Plan()
            {
                var type = typeof(T);
                var a = Expression.Parameter(type, "left");
                var b = Expression.Parameter(type, "right");
                if (type == typeof(string) || type.IsValueType) {
                    Copy = value => value;
                    Same = System.Collections.Generic.EqualityComparer<T>.Default.Equals;
                    return;
                }
                if (type.IsArray) {
                    Copy = Expression.Lambda<Func<T,T>>(Operation("CopyArray",type.GetElementType(),a),a).Compile();
                    Same = Expression.Lambda<Func<T,T,bool>>(Operation("SameArray",type.GetElementType(),a,b),a,b).Compile();
                    return;
                }
                if (!type.IsDefined(typeof(DataContractAttribute),false))
                    throw new InvalidOperationException("未支持的消息成员类型：" + type);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var fields = type.GetFields(flags);
                var clone = Expression.Variable(type, "clone");
                var steps = new System.Collections.Generic.List<Expression> {
                    Expression.Assign(clone, Expression.Convert(Expression.Call(a, typeof(object).GetMethod("MemberwiseClone",flags)),type))
                };
                var members = type.GetMembers(flags).Where(m => m.IsDefined(typeof(DataMemberAttribute),false)).ToArray();
                var persisted = new System.Collections.Generic.HashSet<string>(members.Select(m =>
                    m is PropertyInfo ? "<"+m.Name+">k__BackingField" : m.Name));
                foreach (var field in fields) {
                    var target = Expression.Field(clone,field);
                    if (!persisted.Contains(field.Name)) {
                        // Only the optimistic concurrency stamp travels with detached edits.
                        // Derived caches (e.g. a resolved downloaded book) are rebuilt from the copy.
                        if(type != typeof(Message) || (field.Name!="ReadGeneration" && field.Name!="ReadPath"))
                            steps.Add(Expression.Assign(target,Expression.Default(field.FieldType)));
                    } else if (!field.FieldType.IsValueType && field.FieldType != typeof(string))
                        steps.Add(Expression.Assign(target, Operation("Clone",field.FieldType,Expression.Field(a,field))));
                }
                steps.Add(clone);
                Copy = Expression.Lambda<Func<T,T>>(Expression.Block(new[]{clone},steps),a).Compile();
                Expression same = Expression.Constant(true);
                foreach (var member in members) {
                    var x=Expression.MakeMemberAccess(a,member);
                    var y=Expression.MakeMemberAccess(b,member);
                    var check = x.Type.IsValueType || x.Type == typeof(string)
                        ? (Expression)Expression.Equal(x,y) : Operation("Equal",x.Type,x,y);
                    if (x.Type==typeof(DateTime) || x.Type==typeof(DateTime?))
                        check=Expression.Call(typeof(MessageGraph),"SameArchiveDate",null,
                            Expression.Convert(x,typeof(DateTime?)),Expression.Convert(y,typeof(DateTime?)));
                    same = Expression.AndAlso(same,check);
                }
                Same = Expression.Lambda<Func<T,T,bool>>(same,a,b).Compile();
            }
        }
    }
}
