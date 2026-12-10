Imports System.IO
Imports System.Net.Http
Imports System.Net.Http.Headers
Imports System.Text
Imports System.Threading
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq
Imports VSAgent.Ollama
Imports VSAgent.Protocol.InferenceProvider
Imports VSAgent.Protocol.Settings

Public Class OllamaClient
    Implements IInferenceProvider
    Implements IDisposable

    Private ReadOnly _http As HttpClient
    Private disposedValue As Boolean
    Private _context_length_retrieved As Boolean = False

    Private ReadOnly _thinkingBuffer As New StringBuilder()
    Private ReadOnly _contentBuffer As New StringBuilder()

    Private _lastThinkingFlush As DateTime = DateTime.UtcNow
    Private _lastContentFlush As DateTime = DateTime.UtcNow

    Public Event ThinkingReceived(text As String) Implements IInferenceProvider.ThinkingReceived
    Public Event ContentReceived(text As String) Implements IInferenceProvider.ContentReceived
    Public Event StatisticsReceived(statistics As String) Implements IInferenceProvider.StatisticsReceived

    Private _sessionStats As New OllamaSessionStatistics

    Private _settings As VSAgentSettings

    Public Sub New(settings As VSAgentSettings)
        _settings = settings

        _http = New HttpClient With {
            .BaseAddress = New Uri(_settings.InferenceProviderBaseURL),
            .Timeout = Timeout.InfiniteTimeSpan
        }

        _http.DefaultRequestHeaders.Authorization = New AuthenticationHeaderValue("Bearer", "ollama")
    End Sub

    Public Async Function SendAsync(messages As JArray, tools As JArray, cancellationToken As CancellationToken) As Task(Of InferenceProviderAssistantResponse) Implements IInferenceProvider.SendAsync
        Dim body As New JObject From {
            {"model", _settings.Model},
            {"messages", messages},
            {"tools", tools},
            {"tool_choice", "auto"},
            {"think", If(_settings?.ReasoningEffort Is Nothing, "medium", _settings.ReasoningEffort)},
            {"reasoning_effort", If(_settings?.ReasoningEffort Is Nothing, "medium", _settings.ReasoningEffort)},
            {"stream", True},
            {"options", New JObject From {
                {"num_ctx", If(_settings?.NumCtx > 0, _settings.NumCtx, 32768)},
                {"num_predict", If(_settings?.NumPredict > 0, _settings.NumPredict, 8192)}
            }}
        }

        Using request As New HttpRequestMessage(HttpMethod.Post, "api/chat")
            request.Content = New StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json")

            Using response = Await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)

                Dim errorText As String = Nothing

                If Not response.IsSuccessStatusCode Then
                    errorText = Await response.Content.ReadAsStringAsync(cancellationToken)

                    Throw New InvalidOperationException($"Ollama returned {CInt(response.StatusCode)}: {errorText}")
                End If

                Using stream = Await response.Content.ReadAsStreamAsync(cancellationToken)
                    Using reader As New StreamReader(stream)
                        Return Await ReadStreamAsync(reader, cancellationToken)
                    End Using
                End Using
            End Using
        End Using
    End Function

    Private Async Function ReadStreamAsync(reader As StreamReader, cancellationToken As CancellationToken) As Task(Of InferenceProviderAssistantResponse) Implements IInferenceProvider.ReadStreamAsync
        Dim result As New InferenceProviderAssistantResponse()
        Dim thinkingBuilder As New StringBuilder
        Dim contentBuilder As New StringBuilder()

        While True

            cancellationToken.ThrowIfCancellationRequested()

            Dim line = Await reader.ReadLineAsync(cancellationToken)

            ' This will handle the httpstream ending unexpectedly
            If line Is Nothing Then
                Exit While
            End If

            If String.IsNullOrWhiteSpace(line) Then
                Continue While
            End If

            Dim chunk = JObject.Parse(line)

            Dim message = TryCast(chunk("message"), JObject)

            If message IsNot Nothing Then

                Dim thinking = message.Value(Of String)("thinking")

                If Not String.IsNullOrEmpty(thinking) Then
                    thinkingBuilder.Append(thinking)
                    _thinkingBuffer.Append(thinking)

                    If ShouldFlush(_thinkingBuffer, _lastThinkingFlush) Then
                        Dim text = _thinkingBuffer.ToString()

                        _thinkingBuffer.Clear()
                        _lastThinkingFlush = DateTime.UtcNow

                        RaiseEvent ThinkingReceived(text)
                    End If
                End If

                Dim content = message.Value(Of String)("content")

                If Not String.IsNullOrEmpty(content) Then
                    contentBuilder.Append(content)
                    _contentBuffer.Append(content)
                    If ShouldFlush(_contentBuffer, _lastContentFlush) Then
                        Dim text = _contentBuffer.ToString()

                        _contentBuffer.Clear()
                        _lastContentFlush = DateTime.UtcNow

                        RaiseEvent ContentReceived(text)
                    End If
                End If

                Dim toolCalls = TryCast(message("tool_calls"), JArray)

                If toolCalls IsNot Nothing Then
                    For Each toolCallToken In toolCalls
                        Dim toolCall = TryCast(toolCallToken, JObject)

                        If toolCall Is Nothing Then
                            Continue For
                        End If

                        Dim functionObject = TryCast(toolCall("function"), JObject)

                        If functionObject Is Nothing Then
                            Continue For
                        End If

                        Dim arguments = TryCast(functionObject("arguments"), JObject)

                        result.ToolCalls.Add(
                            New InferenceProviderToolCall With {
                                .Id = toolCall.Value(Of String)("id"),
                                .Name = functionObject.Value(Of String)("name"),
                                .Arguments = If(arguments, New JObject())
                            })
                    Next
                End If
            End If

            ' When done is received
            If chunk.Value(Of Boolean?)("done").GetValueOrDefault(False) Then
                result.DoneReason = chunk.Value(Of String)("done_reason")
                result.PromptEvalCount = chunk.Value(Of Integer?)("prompt_eval_count").GetValueOrDefault(0)
                result.EvalCount = chunk.Value(Of Integer?)("eval_count").GetValueOrDefault(0)

                _sessionStats.AddStatistic(chunk)
                Exit While
            End If
        End While

        ' Get the context_length if it hasn't been retrieved yet
        If Not _context_length_retrieved Then
            Dim ctxLength = Await GetContextLengthAsync(cancellationToken)
            _sessionStats.ContextLength = ctxLength
            _context_length_retrieved = True
        End If

        If _thinkingBuffer.Length > 0 Then
            RaiseEvent ThinkingReceived(_thinkingBuffer.ToString())
            _thinkingBuffer.Clear()
        End If

        If _contentBuffer.Length > 0 Then
            RaiseEvent ContentReceived(_contentBuffer.ToString())
            _contentBuffer.Clear()
        End If

        RaiseEvent StatisticsReceived(_sessionStats.ToString())

        result.Thinking = thinkingBuilder.ToString()

        result.Content = contentBuilder.ToString()

        result.Statistics = _sessionStats.ToString()

        Debug.WriteLine(
            $"Ollama finished: Reason={result.DoneReason}, " &
            $"Prompt={result.PromptEvalCount}, " &
            $"Generated={result.EvalCount}, " &
            $"Tools={result.ToolCalls.Count}, " &
            $"ContentLength={result.Content.Length}")

        Return result
    End Function

    Private Shared Function ShouldFlush(buffer As StringBuilder, lastFlush As DateTime) As Boolean
        If buffer.Length = 0 Then
            Return False
        End If

        If DateTime.UtcNow - lastFlush >= TimeSpan.FromMilliseconds(75) Then
            Return True
        End If

        Dim lastChar = buffer(buffer.Length - 1)

        Return lastChar = ControlChars.Lf OrElse lastChar = "."c OrElse lastChar = ":"c OrElse lastChar = ";"c
    End Function

    Public Async Function GetModelsAsync(cancellationToken As CancellationToken) As Task(Of List(Of InferenceProviderModel)) Implements IInferenceProvider.GetModelsAsync
        Using request As New HttpRequestMessage(HttpMethod.Get, "/api/tags")
            Using response = Await _http.SendAsync(request, cancellationToken)
                response.EnsureSuccessStatusCode()

                Dim json = Await response.Content.ReadAsStringAsync()

                Dim root = JObject.Parse(json)

                Return root("models").Select(
                    Function(m) New InferenceProviderModel With {
                        .Id = m.Value(Of String)("name"),
                        .Name = m.Value(Of String)("name"),
                        .Size = m.Value(Of Long)("size")
                    }).ToList()
            End Using
        End Using
    End Function

    Public Sub SetSettings(settings As VSAgentSettings) Implements IInferenceProvider.SetSettings
        _settings = settings
    End Sub

    Public Async Function GetContextLengthAsync(cancellationToken As CancellationToken) As Task(Of Integer) Implements IInferenceProvider.GetContextLengthAsync
        Using request As New HttpRequestMessage(HttpMethod.Get, "/api/ps")
            Using response = Await _http.SendAsync(request, cancellationToken)
                response.EnsureSuccessStatusCode()

                Dim json = Await response.Content.ReadAsStringAsync()

                Dim root = JObject.Parse(json)

                Return root("models").Select(Function(m) m.Value(Of Integer)("context_length")).FirstOrDefault()
            End Using
        End Using
    End Function

    Protected Overridable Sub Dispose(disposing As Boolean)
        If Not disposedValue Then
            If disposing Then
                _http.Dispose()
            End If

            ' TODO: free unmanaged resources (unmanaged objects) and override finalizer
            ' TODO: set large fields to null
            disposedValue = True
        End If
    End Sub

    ' ' TODO: override finalizer only if 'Dispose(disposing As Boolean)' has code to free unmanaged resources
    ' Protected Overrides Sub Finalize()
    '     ' Do not change this code. Put cleanup code in 'Dispose(disposing As Boolean)' method
    '     Dispose(disposing:=False)
    '     MyBase.Finalize()
    ' End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
        ' Do not change this code. Put cleanup code in 'Dispose(disposing As Boolean)' method
        Dispose(disposing:=True)
        GC.SuppressFinalize(Me)
    End Sub

    Public Function SerializeToolArguments(arguments As JObject) As JToken Implements IInferenceProvider.SerializeToolArguments
        Return arguments.DeepClone()
    End Function

    Public Function CreateUserMessage(prompt As String, attachments As IEnumerable(Of PromptAttachment)) As JObject Implements IInferenceProvider.CreateUserMessage
        Throw New NotImplementedException()
    End Function
End Class