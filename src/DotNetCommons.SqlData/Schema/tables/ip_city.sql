CREATE TABLE `ip_city` (
  `ip` binary(16) NOT NULL,
  `country` int DEFAULT NULL,
  `state` int DEFAULT NULL,
  `city` int DEFAULT NULL,
  PRIMARY KEY (`ip`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci ROW_FORMAT=COMPRESSED;
