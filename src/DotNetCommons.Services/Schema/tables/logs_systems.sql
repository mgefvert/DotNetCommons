CREATE TABLE `logs_systems` (
  `id` int NOT NULL AUTO_INCREMENT,
  `appName` varchar(80) NOT NULL,
  `environment` varchar(20) NOT NULL,
  `hostName` varchar(80) NOT NULL,
  PRIMARY KEY (`id`),
  UNIQUE KEY `appName_environment_hostName` (`appName`,`environment`,`hostName`) USING BTREE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
