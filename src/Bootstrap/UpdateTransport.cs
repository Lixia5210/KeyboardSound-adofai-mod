using System;

namespace KeyboardSound.Bootstrap
{
    internal interface IUpdateTransport
    {
        /// <summary>Downloads one HTTPS response body, throwing on any non-2xx status.</summary>
        byte[] Download(Uri uri, long maxBytes, string accept, int timeoutMs);
    }

    internal sealed class UpdateHttpException : Exception
    {
        public UpdateHttpException(int statusCode, string message, Exception innerException)
            : base(message, innerException)
        {
            StatusCode = statusCode;
        }

        public int StatusCode { get; }
    }
}
