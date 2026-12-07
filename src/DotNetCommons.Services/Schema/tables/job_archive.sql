CREATE TABLE `job_archive` (
  `id` bigint NOT NULL AUTO_INCREMENT COMMENT 'Job serial ID',
  `jobTypeId` int NOT NULL COMMENT 'Job ID, links to job_types',
  `jobId` varchar(36) NOT NULL COMMENT 'UUID',
  `priority` int NOT NULL DEFAULT '0' COMMENT 'Job priority',
  `attempts` int NOT NULL DEFAULT '0' COMMENT 'Attempts',
  `createdZ` datetime NOT NULL COMMENT 'Job creation time',
  `startedZ` datetime DEFAULT NULL COMMENT 'When job was picked up by a worker, NULL if no worker processing',
  `closedZ` datetime DEFAULT NULL COMMENT 'When this job was completed',
  `success` bit(1) DEFAULT NULL COMMENT 'Success or fail?',
  `payload` json DEFAULT NULL COMMENT 'Payload',
  `result` json DEFAULT NULL COMMENT 'Result',
  `error` varchar(255) DEFAULT NULL COMMENT 'Textual error on failure',
  PRIMARY KEY (`id`),
  KEY `jobTypeId` (`jobTypeId`),
  KEY `jobId` (`jobId`),
  CONSTRAINT `job_archive_ibfk_1` FOREIGN KEY (`jobTypeId`) REFERENCES `job_types` (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci ROW_FORMAT=COMPRESSED;
