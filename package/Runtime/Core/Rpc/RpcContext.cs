namespace Soso.Net.Behaviors.Rpc
{
	public readonly struct RpcContext
	{
		public readonly ushort SenderId;
		public bool IsValid() => SenderId != 0;
		
		public RpcContext(ushort senderId)
		{
			SenderId = senderId;
		}
	}
}
