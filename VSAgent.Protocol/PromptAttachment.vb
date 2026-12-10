Namespace InferenceProvider
    Public Class PromptAttachment
        Public Property FileName As String
        Public Property MimeType As String
        Public Property Data As Byte()

        Public ReadOnly Property Base64 As String
            Get
                Return Convert.ToBase64String(Data)
            End Get
        End Property

        Public ReadOnly Property DataUri As String
            Get
                Return $"data:{MimeType};base64,{Base64}"
            End Get
        End Property
    End Class
End Namespace