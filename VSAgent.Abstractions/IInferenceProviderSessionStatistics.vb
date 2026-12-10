Imports Newtonsoft.Json.Linq
Imports VSAgent.Protocol.InferenceProvider

Public Interface IInferenceProviderSessionStatistics
    Property Statistics As List(Of InferenceProviderSessionStatistic)
    Sub AddStatistic(statisticsData As JObject)
    Function ToString() As String
End Interface
