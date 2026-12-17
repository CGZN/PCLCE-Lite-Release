using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.Utils;

namespace PCL.Core.IO.Net.Http;

public static class HttpResponseExtension
{
    extension(HttpResponseMessage responseMessage)
    {
        public bool IsSuccess => responseMessage.IsSuccessStatusCode;

        public string AsString() { return responseMessage.AsStringAsync().GetAwaiter().GetResult(); }

        public async Task<string> AsStringAsync(CancellationToken ct = default)
        {
            try
            {
                return await responseMessage.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            } catch(TaskCanceledException)
            {
                throw new TimeoutException("The request was canceled due to a timeout.");
            } catch(OperationCanceledException)
            {
                throw new TimeoutException("The operation was canceled.");
            }
        }

        public async Task<Stream> AsStreamAsync(CancellationToken ct = default)
        {
            try
            {
                return await responseMessage.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            } catch(TaskCanceledException)
            {
                throw new TimeoutException("The request was canceled due to a timeout.");
            } catch(OperationCanceledException)
            {
                throw new TimeoutException("The operation was canceled.");
            }
        }

        public async Task<T?> AsJsonAsync<T>(
            JsonSerializerOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var stream = await responseMessage.AsStreamAsync(cancellationToken).ConfigureAwait(false);
                return await JsonSerializer.DeserializeAsync<T>(stream, options ?? JsonCompat.SerializerOptions, cancellationToken)
                    .ConfigureAwait(false);
            } catch(JsonException ex)
            {
                throw new InvalidDataException("Failed to deserialize JSON response.", ex);
            }
        }


        public bool TryGetHeader(string name, out string[] values)
        {
            if(responseMessage.Headers.TryGetValues(name, out var headerValues) ||
                responseMessage.Content.Headers.TryGetValues(name, out headerValues))
            {
                values = headerValues.ToArray();
                return true;
            }

            values = [];
            return false;
        }
    }
}