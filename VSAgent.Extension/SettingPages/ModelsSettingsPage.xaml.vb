Imports System.Windows
Imports System.Windows.Controls
Imports Newtonsoft.Json
Imports VSAgent.Protocol.InferenceProvider
Imports VSAgent.Protocol.Settings


Public Class ModelsSettingsPage

    Private _loading As Boolean = True
    Private ReadOnly _agentHostClient As AgentHostClient


    Public Sub New(ahc As AgentHostClient)
        _agentHostClient = ahc
        InitializeComponent()

        cmbProvider.ItemsSource = [Enum].GetValues(GetType(InferenceProviderType))

        AddHandler DataContextChanged, AddressOf ModelsSettingsPage_DataContextChanged
    End Sub

    Private Sub ModelsSettingsPage_DataContextChanged(sender As Object, e As DependencyPropertyChangedEventArgs)

        Dim config = TryCast(DataContext, VSAgentSettings)

        If config Is Nothing Then Return

        _loading = True

        cmbProvider.SelectedItem = config.InferenceProvider

        cmbModel.ItemsSource = config.InferenceProviderModels

        _loading = False

    End Sub

    Private Sub cmbProvider_SelectionChanged(sender As Object, e As SelectionChangedEventArgs)

        If _loading Then Return

        Dim config = TryCast(DataContext, VSAgentSettings)

        If config Is Nothing OrElse cmbProvider.SelectedItem Is Nothing Then Return

        config.InferenceProvider = DirectCast(cmbProvider.SelectedItem, InferenceProviderType)

        Dim modelsJson = _agentHostClient.SendGetModelsAsync().Result
        Dim availableModels = JsonConvert.DeserializeObject(Of List(Of InferenceProviderModel))(modelsJson.Content)

        _cmbModel.ItemsSource = availableModels.Select(Function(c) c.Id).ToList()

    End Sub

End Class
