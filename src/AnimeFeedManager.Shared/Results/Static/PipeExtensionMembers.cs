namespace AnimeFeedManager.Shared.Results.Static;

/// <summary>Passes a task's value to the next function without awaiting mid-chain, e.g. <c>Result&lt;T, TError&gt;.Success</c> to enter a chain.</summary>
public static class PipeExtensionMembers
{
    extension<T>(Task<T> task)
    {
        public async Task<TOut> Then<TOut>(Func<T, TOut> next) => next(await task);
    }
}
