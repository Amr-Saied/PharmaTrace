using Grpc.Core;
using PharmaTrace.Application.Serialization;
using PharmaTrace.Line.V1;

namespace PharmaTrace.Api.Serialization;

/// <summary>The operator starts the line with their own login, so the company filter works here too.</summary>
internal sealed class ProductionLineGrpcService(ProductionLineService line) : ProductionLine.ProductionLineBase
{
    private const int MaximumCount = 1_000;

    public override async Task<ListWaitingBatchesReply> ListWaitingBatches(
        ListWaitingBatchesRequest request, ServerCallContext context)
    {
        var reply = new ListWaitingBatchesReply();
        reply.Batches.AddRange((await line.ListWaitingBatchesAsync(context.CancellationToken))
            .Select(batch => new WaitingBatch
            {
                BatchId = batch.BatchId.ToString(),
                ProductId = batch.ProductId.ToString(),
                ProductName = batch.ProductName,
                BatchNumber = batch.BatchNumber,
                Waiting = batch.Waiting,
            }));
        return reply;
    }

    public override async Task<GetWaitingBoxesReply> GetWaitingBoxes(
        GetWaitingBoxesRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.BatchId, out var batchId) || request.Count is < 1 or > MaximumCount)
        {
            throw new RpcException(new Status(
                StatusCode.InvalidArgument, $"Send a batch id and a count from 1 to {MaximumCount}."));
        }

        var boxes = await line.ListWaitingBoxesAsync(
            batchId, request.AfterId, request.Count, context.CancellationToken);
        var reply = new GetWaitingBoxesReply();
        reply.Boxes.AddRange(boxes.Select(box => new WaitingBox { Id = box.Id, Serial = box.Serial }));
        return reply;
    }
}
