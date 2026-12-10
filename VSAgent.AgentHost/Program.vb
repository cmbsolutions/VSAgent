Imports System.Threading
Imports VSAgent.Protocol.Settings

Module Program
    Private isThinking As Boolean = False
    Private isContent As Boolean = False
    Private isTool As Boolean = False
    Private _currentRunCancellation As CancellationTokenSource


    Sub Main(args As String())
        MainAsync(args).GetAwaiter().GetResult()
    End Sub

    Private Async Function MainAsync(args As String()) As Task

        If args.Length > 0 AndAlso args(0).Equals("--log", StringComparison.OrdinalIgnoreCase) Then
            Logger.Initialize("VSAgent.AgentHost")
        End If

        Using vsAgent As New VSAgentPipeClient("VSAgent")

            Console.WriteLine("Connecting to Visual Studio...")

            Await vsAgent.ConnectAsync()

            Dim descriptors = Await vsAgent.GetAvailableToolsAsync()

            Console.WriteLine($"VSAgent AgentHost connected.")

            Console.WriteLine($"{descriptors.Count} Visual Studio tools available.")

            Dim hostServer As New AgentHostPipeServer("VSAgent.AgentHost", vsAgent, descriptors)

            ' Keep the host running until a shutdown signal.
            Await hostServer.Completion

            'Dim inferenceProvider As New StrataClient(_settings)

            'AddHandler inferenceProvider.ThinkingReceived, AddressOf OllamaThinkingReceivedEventHandler
            'AddHandler inferenceProvider.ContentReceived, AddressOf OllamaContentReceivedEventHandler

            'Dim agent As New AgentRunner(vsAgent, inferenceProvider, descriptors)

            'AddHandler agent.ToolStarted, AddressOf AgentToolStartedEventHandler
            'AddHandler agent.ToolCompleted, AddressOf AgentToolCompletedEventHandler
            'AddHandler agent.ToolFailed, AddressOf AgentToolFailedEventHandler



            'Console.WriteLine()
            'Console.ForegroundColor = ConsoleColor.DarkGray
            'Console.WriteLine("Type /exit or /quit to stop.")
            'Console.ForegroundColor = ConsoleColor.White

            'Do
            '    Console.Write("You > ")

            '    Dim prompt = Console.ReadLine()

            '    If String.IsNullOrWhiteSpace(prompt) Then
            '        Continue Do
            '    End If

            '    If prompt.Equals("/exit", StringComparison.OrdinalIgnoreCase) OrElse
            '        prompt.Equals("/quit", StringComparison.OrdinalIgnoreCase) Then
            '        Exit Do
            '    End If

            '    If prompt.Equals("/cancel", StringComparison.OrdinalIgnoreCase) Then
            '        _currentRunCancellation?.Cancel()
            '        Continue Do
            '    End If

            '    Try
            '        _currentRunCancellation?.Dispose()
            '        _currentRunCancellation = New CancellationTokenSource()

            '        Await agent.RunAsync(prompt, _currentRunCancellation.Token)

            '        Console.ForegroundColor = ConsoleColor.DarkGray
            '        Console.WriteLine("Type /cancel to cancel the current task.")
            '        Console.ForegroundColor = ConsoleColor.White
            '    Catch ex As Exception
            '        Console.WriteLine()
            '        Console.ForegroundColor = ConsoleColor.Red
            '        Console.WriteLine($"Agent error: {ex}")
            '        Console.ForegroundColor = ConsoleColor.White
            '    End Try

            '    Console.WriteLine()
            'Loop
        End Using
    End Function

    Private Sub OllamaThinkingReceivedEventHandler(text As String)
        If Not isThinking Then
            Console.WriteLine()
            Console.ForegroundColor = ConsoleColor.DarkGray
            Console.Write("Thinking > ")
            Console.ForegroundColor = ConsoleColor.White
            isThinking = True
        End If

        isContent = False
        isTool = False
        Console.ForegroundColor = ConsoleColor.DarkGray
        Console.Write(text)
        Console.ForegroundColor = ConsoleColor.White
    End Sub

    Private Sub OllamaContentReceivedEventHandler(text As String)
        If Not isContent Then
            Console.WriteLine()
            Console.ForegroundColor = ConsoleColor.Cyan
            Console.Write("Assistant > ")
            Console.ForegroundColor = ConsoleColor.White
            isContent = True
        End If

        isThinking = False
        isTool = False
        Console.ForegroundColor = ConsoleColor.Cyan
        Console.Write(text)
        Console.ForegroundColor = ConsoleColor.White
    End Sub

    Private Sub AgentToolStartedEventHandler(toolName As String, toolAction As String)
        If Not isTool Then
            Console.WriteLine()
            Console.ForegroundColor = ConsoleColor.Yellow
            Console.Write($"Tool > {toolName} started... ")
            Console.ForegroundColor = ConsoleColor.White
            isTool = True
        End If

        isThinking = False
        isContent = False
    End Sub

    Private Sub AgentToolCompletedEventHandler(toolName As String)
        Console.ForegroundColor = ConsoleColor.Yellow
        Console.Write(" and completed!")
        Console.ForegroundColor = ConsoleColor.White
        isTool = False
    End Sub

    Private Sub AgentToolFailedEventHandler(toolName As String, message As String)
        Console.ForegroundColor = ConsoleColor.Red
        Console.Write($" and failed! {message}")
        Console.ForegroundColor = ConsoleColor.White
        isTool = False
    End Sub
End Module
