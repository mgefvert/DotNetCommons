CREATE TABLE `job_types` (
  `id` int NOT NULL AUTO_INCREMENT COMMENT 'Unique ID',
  `name` varchar(50) NOT NULL COMMENT 'Job name',
  `defaultExpiration` time DEFAULT NULL COMMENT 'Default expiration of new jobs',
  `defaultPriority` int NOT NULL COMMENT 'Default priority for new jobs',
  `rescheduleDelay` time NOT NULL COMMENT 'Default wait time before rescheduling a job',
  PRIMARY KEY (`id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
