namespace AnimeFeedManager.Shared.Results.Static;

internal static class TraceContextExtensionMembers
{
    extension(TraceContext ctx)
    {
        internal TraceContext AddLog(Action<ILogger> logAction) =>
            ctx with { LogActions = ctx.LogActions.Add(logAction) };

        internal TraceContext WithProperty(string key, object value) =>
            ctx with { Properties = ctx.Properties.SetItem(key, value) };

        internal TraceContext WithProperties(IEnumerable<KeyValuePair<string, object>> props) =>
            ctx with { Properties = ctx.Properties.SetItems(props) };

        private bool IsEmpty => ctx.LogActions.IsEmpty && ctx.Properties.IsEmpty;

        internal TraceContext Merge(TraceContext other) =>
            other.IsEmpty ? ctx
            : ctx.IsEmpty ? other
            : new(ctx.LogActions.AddRange(other.LogActions), ctx.Properties.SetItems(other.Properties));

        /// <summary>Runs the log actions inside a scope holding the properties; no-op when there are no log actions.</summary>
        internal void Write(ILogger logger)
        {
            if (ctx.LogActions.IsEmpty)
                return;

            using (logger.BeginScope(ctx.Properties))
            {
                foreach (var action in ctx.LogActions)
                    action(logger);
            }
        }
    }
}
