using System;
using System.Threading.Tasks;
using Windows.Foundation;

namespace ModernFlyouts.Core
{
    internal static class WinRtBridge
    {
        public static Task<T> ToTask<T>(IAsyncOperation<T> operation)
        {
            if (operation == null)
            {
                return Task.FromResult(default(T));
            }

            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed = (info, status) =>
            {
                try
                {
                    if (status == AsyncStatus.Completed)
                    {
                        tcs.TrySetResult(info.GetResults());
                    }
                    else if (status == AsyncStatus.Canceled)
                    {
                        tcs.TrySetCanceled();
                    }
                    else
                    {
                        Exception err = info.ErrorCode ?? new InvalidOperationException("WinRT async operation failed.");
                        tcs.TrySetException(err);
                    }
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            };
            return tcs.Task;
        }
    }
}
