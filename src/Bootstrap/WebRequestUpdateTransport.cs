using System;
using System.IO;
using System.Net;

namespace KeyboardSound.Bootstrap
{
    /// <summary>
    /// Synchronous .NET Framework / Mono compatible transport. It is only
    /// called from the background update thread, never from Unity's main thread.
    /// </summary>
    internal sealed class WebRequestUpdateTransport : IUpdateTransport
    {
        private static bool _tlsConfigured;

        public byte[] Download(Uri uri, long maxBytes, string accept, int timeoutMs)
        {
            EnsureTls();
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.Method = "GET";
                request.UserAgent = "KeyboardSound-Updater/1.0.0";
                request.Accept = accept;
                request.Timeout = timeoutMs;
                request.ReadWriteTimeout = timeoutMs;
                request.AllowAutoRedirect = true;
                request.Proxy = WebRequest.DefaultWebProxy;

                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    int status = (int)response.StatusCode;
                    if (status < 200 || status > 299)
                    {
                        throw new UpdateHttpException(status, "HTTP " + status + " for " + uri, null);
                    }

                    long contentLength = response.ContentLength;
                    if (contentLength > maxBytes)
                    {
                        throw new UpdateHttpException(
                            status,
                            "Response is larger than the allowed " + maxBytes + " bytes: " + uri,
                            null);
                    }

                    using (Stream stream = response.GetResponseStream())
                    using (var output = new MemoryStream())
                    {
                        if (stream == null)
                        {
                            throw new IOException("Response stream was null for " + uri);
                        }

                        byte[] buffer = new byte[65536];
                        int read;
                        long total = 0;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            total += read;
                            if (total > maxBytes)
                            {
                                throw new UpdateHttpException(
                                    status,
                                    "Response exceeded the allowed " + maxBytes + " bytes: " + uri,
                                    null);
                            }

                            output.Write(buffer, 0, read);
                        }

                        return output.ToArray();
                    }
                }
            }
            catch (UpdateHttpException)
            {
                throw;
            }
            catch (WebException exception)
            {
                int status = 0;
                if (exception.Response is HttpWebResponse response)
                {
                    using (response)
                    {
                        status = (int)response.StatusCode;
                    }
                }

                throw new UpdateHttpException(
                    status,
                    "Request failed for " + uri + ": " + exception.Message,
                    exception);
            }
        }

        private static void EnsureTls()
        {
            if (_tlsConfigured)
            {
                return;
            }

            _tlsConfigured = true;
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            }
            catch
            {
                // Newer runtimes use their safe system default.
            }
        }
    }
}
