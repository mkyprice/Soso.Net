namespace Soso.Net.Models.Packets
{
	/// <summary>
	/// A message that carries the session that sent it.
	/// The server overwrites SenderId with the session it verified from the connection,
	/// so receivers can trust it. <see cref="SessionInfo.SERVER_SESSION_ID"/> means the server sent it.
	/// </summary>
	public interface IVerifiedSender
	{
		public ushort SenderId { get; set; }
	}
}
