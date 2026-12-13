
using Blockchain.Models;

namespace Blockchain.Service
{
    public class MerkleService
    {
        private readonly HashingService _hashingService = new HashingService();

        private string HashTransaction(Transaction transaction) =>
            _hashingService.ComputeHash(transaction.ToRawString());

        public string ComputeMerkleRoot(List<Transaction> transactions)
        {
            if (transactions == null || transactions.Count == 0)
                return _hashingService.ComputeHash("");

            var level = transactions.Select(HashTransaction).ToList();

            while (level.Count > 1)
            {
                var next = new List<string>();

                for (int i = 0; i < level.Count; i += 2)
                {
                    next.Add(i + 1 < level.Count
                        ? _hashingService.ComputeHash(level[i] + level[i + 1])
                        : level[i]);
                }

                level = next;
            }

            return level[0];
        }

        public List<MerkleProofStep>? BuildMerkleProof(List<Transaction> transactions, string txId)
        {
            int index = transactions.FindIndex(t => t.Id == txId);

            if (index < 0)
                return null;

            var level = transactions.Select(HashTransaction).ToList();
            var proof = new List<MerkleProofStep>();

            while (level.Count > 1)
            {
                int siblingIndex = index % 2 == 0 ? index + 1 : index - 1;

                if (siblingIndex < level.Count)
                    proof.Add(new MerkleProofStep(level[siblingIndex], siblingIndex < index));

                var next = new List<string>();

                for (int i = 0; i < level.Count; i += 2)
                {
                    next.Add(i + 1 < level.Count
                        ? _hashingService.ComputeHash(level[i] + level[i + 1])
                        : level[i]);
                }

                level = next;
                index /= 2;
            }

            return proof;
        }

        public bool VerifyMerkleProof(Transaction transaction, List<MerkleProofStep> proof, string expectedRoot)
        {
            if (transaction == null || proof == null || string.IsNullOrWhiteSpace(expectedRoot))
                return false;

            string current = HashTransaction(transaction);

            foreach (var step in proof)
            {
                if (step == null || string.IsNullOrWhiteSpace(step.Hash))
                    return false;

                current = step.IsLeft
                    ? _hashingService.ComputeHash(step.Hash + current)
                    : _hashingService.ComputeHash(current + step.Hash);
            }

            return string.Equals(current, expectedRoot, StringComparison.OrdinalIgnoreCase);
        }

        public List<MerkleProofStep>? GenerateProof(List<string> transactionHashes, int transactionIndex)
        {
            if (transactionHashes == null || transactionIndex < 0 || transactionIndex >= transactionHashes.Count)
                return null;

            var hashes = new List<string>(transactionHashes);
            var proof = new List<MerkleProofStep>();
            int index = transactionIndex;

            while (hashes.Count > 1)
            {
                int siblingIndex = index % 2 == 0 ? index + 1 : index - 1;

                if (siblingIndex < hashes.Count)
                    proof.Add(new MerkleProofStep(hashes[siblingIndex], siblingIndex < index));

                var nextLevel = new List<string>();

                for (int i = 0; i < hashes.Count; i += 2)
                {
                    nextLevel.Add(i + 1 < hashes.Count
                        ? _hashingService.ComputeHash(hashes[i] + hashes[i + 1])
                        : hashes[i]);
                }

                hashes = nextLevel;
                index /= 2;
            }

            return proof;
        }

        public bool VerifyProof(string transactionHash, List<MerkleProofStep> proof, string expectedRoot)
        {
            if (string.IsNullOrWhiteSpace(transactionHash) || proof == null || string.IsNullOrWhiteSpace(expectedRoot))
                return false;

            string currentHash = transactionHash;

            foreach (var step in proof)
            {
                if (step == null || string.IsNullOrWhiteSpace(step.Hash))
                    return false;

                currentHash = step.IsLeft
                    ? _hashingService.ComputeHash(step.Hash + currentHash)
                    : _hashingService.ComputeHash(currentHash + step.Hash);
            }

            return string.Equals(currentHash, expectedRoot, StringComparison.OrdinalIgnoreCase);
        }
    }
}
