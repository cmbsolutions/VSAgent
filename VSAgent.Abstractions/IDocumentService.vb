Imports VSAgent.Protocol.DTO

Public Interface IDocumentService
    Function GetActiveDocumentAsync() As Task(Of ActiveDocumentInfo)

    Function ReadRoslynDocumentAsync(Optional filePath As String = Nothing, Optional documentId As String = Nothing) As Task(Of RoslynDocument)

    Function ReadDocumentAsync(filePath As String) As Task(Of VSAgent.Protocol.DTO.Document)
End Interface
