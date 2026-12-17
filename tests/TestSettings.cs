using Xunit;

// The SQL tests share one database and its demo stock, so test classes run one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
