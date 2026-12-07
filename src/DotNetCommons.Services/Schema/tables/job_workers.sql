CREATE TABLE `job_workers` (
  `id` int NOT NULL AUTO_INCREMENT COMMENT 'Unique ID for each worker process',
  `lastSeenZ` datetime NOT NULL COMMENT 'Timestamp of last heartbeat',
  `address` varchar(50) NOT NULL COMMENT 'IPv4/v6 address',
  `name` varchar(50) NOT NULL COMMENT 'Unique name for this worker (machinename : process)',
  `evictAfter` time NOT NULL COMMENT 'Evict this worker after given time with no heartbeat',
  PRIMARY KEY (`id`),
  UNIQUE KEY `name` (`name`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
