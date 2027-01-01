namespace MediaBrowser.Controller.Net
{
    /// <summary>
    /// An account is online on as many devices as it may be. The message is meant for the person.
    /// </summary>
    public class OnlineLimitException : SecurityException
    {
        /// <summary>
        /// The header that marks this answer, for what stands in front of the server.
        /// </summary>
        public const string Header = "X-Online-Limit";

        /// <summary>
        /// Initializes a new instance of the <see cref="OnlineLimitException"/> class.
        /// </summary>
        /// <param name="message">What to tell the person.</param>
        public OnlineLimitException(string message)
            : base(message)
        {
        }
    }
}
