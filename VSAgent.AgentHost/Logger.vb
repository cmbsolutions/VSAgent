Imports System.IO
Imports System.Text

Public NotInheritable Class Logger

    Private Shared _writer As StreamWriter
    Private Shared ReadOnly _lock As New Object()
    Private Shared _logFile As String

    Private Sub New()
    End Sub

    Public Shared ReadOnly Property LogFile As String
        Get
            Return _logFile
        End Get
    End Property

    Public Shared Sub Initialize(appName As String)
        SyncLock _lock

            If _writer IsNot Nothing Then Return

            Dim folder As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), appName, "Logs")

            Directory.CreateDirectory(folder)

            _logFile = Path.Combine(folder, $"Log_{DateTime.Now:yyyyMMdd_HHmmss_fff}.log")

            _writer = New StreamWriter(_logFile, False, Encoding.UTF8) With {
                .AutoFlush = True
            }

            AddHandler AppDomain.CurrentDomain.ProcessExit, AddressOf OnProcessExit

            Log("Application started")

        End SyncLock
    End Sub

    Public Shared Sub Log(data As String)
        SyncLock _lock

            If _writer Is Nothing Then Return

            _writer.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} | {data}")

        End SyncLock
    End Sub

    Public Shared Sub Close()

        SyncLock _lock

            If _writer Is Nothing Then Return

            Log("Application stopped")

            _writer.Dispose()
            _writer = Nothing

            RemoveHandler AppDomain.CurrentDomain.ProcessExit, AddressOf OnProcessExit

        End SyncLock

    End Sub

    Private Shared Sub OnProcessExit(sender As Object, e As EventArgs)
        Close()
    End Sub

End Class
